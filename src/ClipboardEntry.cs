namespace ClipCycle;

/// <summary>
/// One item saved from the Windows clipboard.
/// Kind is one of: Text, Image, Files.
/// </summary>
public sealed class ClipboardEntry
{
    public string Kind { get; set; } = "Text";
    public string Text { get; set; } = string.Empty;
    public string ImagePath { get; set; } = string.Empty;
    public List<string> Files { get; set; } = [];
    public DateTime CapturedAt { get; set; } = DateTime.Now;
    public string Fingerprint { get; set; } = string.Empty;
    public bool IsPinned { get; set; }
    public string SourceApp { get; set; } = string.Empty;

    public override string ToString() => ToDisplayString("en");

    public string ToDisplayString(string language)
    {
        string time = CapturedAt.ToString("HH:mm:ss");
        bool ru = language == "ru";

        string pin = IsPinned ? "★  " : string.Empty;
        string app = string.IsNullOrWhiteSpace(SourceApp) ? string.Empty : $"  ·  {SourceApp}";
        return pin + (Kind switch
        {
            "Image" => $"{time}  ·  {(ru ? "Изображение" : "Image")}",
            "Files" => $"{time}  ·  {(ru ? "Файлы" : "Files")} ({Files.Count})  ·  {FirstFileName(ru)}",
            _ => $"{time}  ·  {Text.Replace("\r", " ").Replace("\n", " ").Trim()}"
        }) + app;
    }

    private string FirstFileName(bool ru)
    {
        if (Files.Count == 0) return "";
        string name = Path.GetFileName(Files[0]);
        if (Files.Count <= 1) return name;
        return ru ? $"{name} и ещё {Files.Count - 1}" : $"{name} + {Files.Count - 1} more";
    }
}
