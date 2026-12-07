using System.IO.Compression;
using System.Text.Json;

namespace ClipCycle;

public static class BackupService
{
    private const int BackupVersion = 1;

    public static void Export(string destinationPath, IReadOnlyList<ClipboardEntry> history, AppSettings settings)
    {
        using var file = new FileStream(destinationPath, FileMode.Create, FileAccess.ReadWrite, FileShare.None);
        using var archive = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: false);

        var backupEntries = new List<ClipboardEntry>(history.Count);
        foreach (ClipboardEntry source in history)
        {
            var copy = new ClipboardEntry
            {
                Kind = source.Kind,
                Text = source.Text,
                Files = source.Files?.ToList() ?? [],
                CapturedAt = source.CapturedAt,
                Fingerprint = source.Fingerprint,
                IsPinned = source.IsPinned,
                SourceApp = source.SourceApp
            };

            if (source.Kind == "Image")
            {
                if (string.IsNullOrWhiteSpace(source.ImagePath) || !File.Exists(source.ImagePath))
                    throw new FileNotFoundException("A saved image referenced by the history could not be found.", source.ImagePath);

                string archivePath = "Images/" + Guid.NewGuid().ToString("N") + ".png";
                ZipArchiveEntry imageEntry = archive.CreateEntry(archivePath, CompressionLevel.Optimal);
                using Stream sourceStream = File.OpenRead(source.ImagePath);
                using Stream targetStream = imageEntry.Open();
                sourceStream.CopyTo(targetStream);
                copy.ImagePath = archivePath;
            }

            backupEntries.Add(copy);
        }

        var manifest = new BackupManifest
        {
            Version = BackupVersion,
            CreatedAt = DateTime.UtcNow,
            Entries = backupEntries,
            Settings = settings.Clone()
        };

        ZipArchiveEntry manifestEntry = archive.CreateEntry("history.json", CompressionLevel.Optimal);
        using Stream manifestStream = manifestEntry.Open();
        JsonSerializer.Serialize(manifestStream, manifest, new JsonSerializerOptions { WriteIndented = true });
    }

    public static BackupRestoreResult Restore(string archivePath, string imagesDirectory)
    {
        using var file = new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var archive = new ZipArchive(file, ZipArchiveMode.Read, leaveOpen: false);
        ZipArchiveEntry manifestEntry = archive.GetEntry("history.json")
            ?? throw new InvalidDataException("The selected file is not a ClipCycle backup.");

        BackupManifest manifest;
        using (Stream stream = manifestEntry.Open())
        {
            manifest = JsonSerializer.Deserialize<BackupManifest>(stream)
                ?? throw new InvalidDataException("The backup manifest is empty.");
        }

        if (manifest.Version != BackupVersion)
            throw new InvalidDataException("This backup version is not supported by this ClipCycle version.");
        if (manifest.Entries is null || manifest.Entries.Count > 250)
            throw new InvalidDataException("The backup contains an invalid number of history entries.");

        foreach (ClipboardEntry entry in manifest.Entries)
        {
            if (entry is null || entry.Kind is not ("Text" or "Image" or "Files"))
                throw new InvalidDataException("The backup contains an invalid history entry.");
            entry.Files ??= [];
            entry.SourceApp ??= string.Empty;
            if (entry.Kind == "Image")
            {
                string imagePath = (entry.ImagePath ?? string.Empty).Replace('\\', '/');
                if (!imagePath.StartsWith("Images/", StringComparison.Ordinal) ||
                    imagePath.Contains("..", StringComparison.Ordinal) || imagePath.Contains(':'))
                    throw new InvalidDataException("The backup contains an invalid image path.");
                if (archive.GetEntry(imagePath) is null)
                    throw new InvalidDataException("An image file referenced by the backup is missing.");
            }
        }

        Directory.CreateDirectory(imagesDirectory);
        var createdImages = new List<string>();
        try
        {
            foreach (ClipboardEntry entry in manifest.Entries.Where(item => item.Kind == "Image"))
            {
                string imageEntryPath = entry.ImagePath.Replace('\\', '/');
                ZipArchiveEntry imageEntry = archive.GetEntry(imageEntryPath)!;
                string destination = Path.Combine(imagesDirectory, Guid.NewGuid().ToString("N") + ".png");
                using Stream source = imageEntry.Open();
                using var target = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                source.CopyTo(target);
                createdImages.Add(destination);
                entry.ImagePath = destination;
            }

            AppSettings restoredSettings = manifest.Settings ?? AppSettings.CreateDefault();
            AppSettings defaults = AppSettings.CreateDefault();
            restoredSettings.Language = restoredSettings.Language == "ru" ? "ru" : "en";
            restoredSettings.Theme = ThemeManager.Normalize(restoredSettings.Theme);
            restoredSettings.Previous ??= defaults.Previous;
            restoredSettings.Next ??= defaults.Next;
            restoredSettings.ShowWindow ??= defaults.ShowWindow;
            restoredSettings.PrivateMode ??= defaults.PrivateMode;
            restoredSettings.QuickPicker ??= defaults.QuickPicker;
            restoredSettings.ExcludedApps ??= [];
            restoredSettings.ExcludedApps = restoredSettings.ExcludedApps
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => Path.GetFileNameWithoutExtension(value.Trim()))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (restoredSettings.RetentionDays is not (0 or 1 or 7 or 30 or 90 or 365))
                restoredSettings.RetentionDays = defaults.RetentionDays;
            if (restoredSettings.Previous.VirtualKey == 0) restoredSettings.Previous = defaults.Previous;
            if (restoredSettings.Next.VirtualKey == 0) restoredSettings.Next = defaults.Next;
            if (restoredSettings.ShowWindow.VirtualKey == 0) restoredSettings.ShowWindow = defaults.ShowWindow;
            if (restoredSettings.PrivateMode.VirtualKey == 0) restoredSettings.PrivateMode = defaults.PrivateMode;
            if (restoredSettings.QuickPicker.VirtualKey == 0) restoredSettings.QuickPicker = defaults.QuickPicker;
            return new BackupRestoreResult(manifest.Entries, restoredSettings);
        }
        catch
        {
            foreach (string image in createdImages)
            {
                try { File.Delete(image); } catch { }
            }
            throw;
        }
    }

}

public sealed class BackupManifest
{
    public BackupManifest() { }
    public int Version { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<ClipboardEntry> Entries { get; set; } = [];
    public AppSettings? Settings { get; set; }
}

public sealed record BackupRestoreResult(List<ClipboardEntry> Entries, AppSettings Settings);
