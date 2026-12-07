using System.Collections.Specialized;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ClipCycle;

public sealed class MainForm : Form
{
    public const string WindowTitle = "ClipCycle";
    private const int MaxHistoryItems = 250;
    private const int HotkeyPrevious = 1;
    private const int HotkeyNext = 2;
    private const int HotkeyShowWindow = 3;
    private const int HotkeyPrivateMode = 4;
    private const int HotkeyQuickPicker = 5;

    private readonly List<ClipboardEntry> _history = [];
    private readonly List<ClipboardEntry> _visibleEntries = [];
    private readonly string _dataDirectory;
    private readonly string _imagesDirectory;
    private readonly string _historyFile;
    private readonly string _settingsFile;
    private AppSettings _settings = AppSettings.CreateDefault();

    private readonly ListBox _historyList = new();
    private readonly TextBox _searchBox = new();
    private readonly TabControl _typeFilterTabs = new();
    private readonly TextBox _previewBox = new();
    private readonly Label _typeLabel = new();
    private readonly Label _countLabel = new();
    private readonly ToolStripStatusLabel _statusLabel = new("Starting...");
    private readonly ToolStripStatusLabel _privateModeStatusLabel = new();
    private readonly NotifyIcon _trayIcon = new();
    private readonly Label _titleLabel = new();
    private readonly Label _listHeading = new();
    private readonly Label _helpLabel = new();
    private readonly Button _previousButton = new();
    private readonly Button _nextButton = new();
    private readonly Button _applyButton = new();
    private readonly Button _deleteButton = new();
    private readonly Button _pinButton = new();
    private readonly Button _clearButton = new();
    private readonly GearButton _settingsButton = new();
    private readonly Panel _notesPanel = new();
    private readonly StatusStrip _statusStrip = new();
    private readonly Label _notesTitle = new();
    private readonly Label _notesInstructions = new();
    private readonly ToolStripMenuItem _trayOpenItem = new();
    private readonly ToolStripMenuItem _trayExitItem = new();
    private readonly ContextMenuStrip _trayMenu = new();
    private readonly ToolTip _toolTip = new();

    private int _activeIndex = -1; // chronological order: oldest = 0, newest = last
    private bool _clipboardListenerRegistered;
    private bool _previousHotkeyRegistered;
    private bool _nextHotkeyRegistered;
    private bool _showHotkeyRegistered;
    private bool _privateModeHotkeyRegistered;
    private bool _quickPickerHotkeyRegistered;
    private uint? _selfWriteClipboardSequence;
    private readonly List<string> _hotkeyRegistrationFailures = [];
    private bool _privateMode; // Always starts OFF; deliberately not persisted.
    private bool _refreshingHistoryList;
    private bool _populatingTypeFilter;
    private bool _allowExit;
    private bool _systemEventsSubscribed;
    private readonly System.Windows.Forms.Timer _cleanupTimer = new() { Interval = 60 * 60 * 1000 };
    private QuickPickerForm? _quickPickerForm;

    public MainForm()
    {
        Text = WindowTitle;
        Icon = CreateClipCycleIcon();
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(800, 560);
        Size = new Size(1000, 680);
        ShowInTaskbar = false;

        _dataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ClipCycle");
        _imagesDirectory = Path.Combine(_dataDirectory, "Images");
        _historyFile = Path.Combine(_dataDirectory, "history.json");
        _settingsFile = Path.Combine(_dataDirectory, "settings.json");
        _settings = LoadSettings();

        Directory.CreateDirectory(_dataDirectory);
        Directory.CreateDirectory(_imagesDirectory);

        BuildInterface();
        InitializeTrayIcon();
        LoadHistory();
        CleanupExpiredEntries(showStatus: false);
        RefreshHistoryList(selectActive: true);
        _cleanupTimer.Tick += (_, _) => CleanupExpiredEntries(showStatus: false);
        _cleanupTimer.Start();
        ApplyTheme();
        try
        {
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            _systemEventsSubscribed = true;
        }
        catch
        {
            // Manual Light/Dark themes still work if system preference notifications are unavailable.
        }

        Shown += (_, _) =>
        {
            if (_hotkeyRegistrationFailures.Count > 0)
            {
                string warning = GetHotkeyRegistrationWarning();
                UpdateStatus(warning);
                _trayIcon.BalloonTipTitle = WindowTitle;
                _trayIcon.BalloonTipText = warning.Length > 240 ? warning[..240] : warning;
                _trayIcon.BalloonTipIcon = ToolTipIcon.Warning;
                _trayIcon.ShowBalloonTip(6000);
            }
            else
            {
                UpdateStatus(T("statusReady"));
            }
            HideToTray();
            CaptureClipboard();
        };

        FormClosing += (_, e) =>
        {
            if (!_allowExit && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                HideToTray();
                return;
            }

            SaveHistory();
            _cleanupTimer.Stop();
            _cleanupTimer.Dispose();
            if (_systemEventsSubscribed)
                SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        };
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);

        _clipboardListenerRegistered = NativeMethods.AddClipboardFormatListener(Handle);
        RegisterHotkeys(showWarning: false);

        if (!_clipboardListenerRegistered)
            UpdateStatus(_settings.Language == "ru"
                ? "Не удалось включить отслеживание буфера обмена."
                : "Could not start clipboard monitoring.");
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        if (_clipboardListenerRegistered)
            NativeMethods.RemoveClipboardFormatListener(Handle);
        UnregisterHotkeys();
        _clipboardListenerRegistered = false;

        base.OnHandleDestroyed(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativeMethods.WmClipboardUpdate)
        {
            CaptureClipboard();
        }
        else if (m.Msg == NativeMethods.WmShowApp)
        {
            BringWindowToFront();
        }
        else if (m.Msg == NativeMethods.WmHotkey)
        {
            switch (m.WParam.ToInt32())
            {
                case HotkeyPrevious:
                    MoveHistory(-1);
                    break;
                case HotkeyNext:
                    MoveHistory(1);
                    break;
                case HotkeyShowWindow:
                    BringWindowToFront();
                    break;
                case HotkeyPrivateMode:
                    TogglePrivateMode();
                    break;
                case HotkeyQuickPicker:
                    if (_settings.QuickPickerEnabled) ShowQuickPicker();
                    break;
            }
        }

        base.WndProc(ref m);
    }

    private void BuildInterface()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(12)
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 10)
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _titleLabel.AutoSize = true;
        _titleLabel.Font = new Font(Font.FontFamily, 16, FontStyle.Bold);
        _titleLabel.Anchor = AnchorStyles.Left;
        _titleLabel.Margin = new Padding(0, 4, 0, 4);
        _countLabel.AutoSize = true;
        _countLabel.Anchor = AnchorStyles.Right;
        _countLabel.TextAlign = ContentAlignment.MiddleRight;
        _countLabel.Margin = new Padding(0, 8, 0, 0);
        header.Controls.Add(_titleLabel, 0, 0);
        header.Controls.Add(_countLabel, 1, 0);
        root.Controls.Add(header, 0, 0);

        var split = new SplitContainer
        {
            Size = new Size(900, 500),
            Orientation = Orientation.Vertical,
            FixedPanel = FixedPanel.Panel1
        };
        split.Panel1MinSize = 220;
        split.Panel2MinSize = 260;
        split.SplitterDistance = 380;
        split.Dock = DockStyle.Fill;

        var leftPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(0, 0, 8, 0)
        };
        leftPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        leftPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        leftPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _listHeading.AutoSize = true;
        _listHeading.Font = new Font(Font, FontStyle.Bold);
        _listHeading.Margin = new Padding(0, 0, 0, 6);
        _searchBox.Dock = DockStyle.Fill;
        _searchBox.Margin = new Padding(0, 0, 0, 6);
        _searchBox.PlaceholderText = T("searchPlaceholder");
        _searchBox.TextChanged += (_, _) => RefreshHistoryList(selectActive: false);
        _typeFilterTabs.Dock = DockStyle.Fill;
        _typeFilterTabs.Margin = new Padding(0);
        _typeFilterTabs.TabPages.Add(new TabPage { Tag = "all" });
        _typeFilterTabs.TabPages.Add(new TabPage { Tag = "text" });
        _typeFilterTabs.TabPages.Add(new TabPage { Tag = "links" });
        _typeFilterTabs.TabPages.Add(new TabPage { Tag = "images" });
        _typeFilterTabs.TabPages.Add(new TabPage { Tag = "files" });
        _typeFilterTabs.SelectedIndexChanged += (_, _) =>
        {
            if (_populatingTypeFilter) return;
            MoveHistoryListToSelectedFilterTab();
            RefreshHistoryList(selectActive: false);
        };
        _historyList.Dock = DockStyle.Fill;
        _historyList.Font = new Font("Segoe UI", 10);
        _historyList.IntegralHeight = false;
        _historyList.FormattingEnabled = true;
        _historyList.Format += (_, e) =>
        {
            if (e.ListItem is ClipboardEntry entry)
                e.Value = entry.ToDisplayString(_settings.Language);
        };
        _historyList.SelectedIndexChanged += (_, _) =>
        {
            if (_refreshingHistoryList) return;
            ShowSelectedPreview();
            UpdatePinButton();
        };
        leftPanel.Controls.Add(_listHeading, 0, 0);
        leftPanel.Controls.Add(_searchBox, 0, 1);
        _typeFilterTabs.TabPages[0].Controls.Add(_historyList);
        leftPanel.Controls.Add(_typeFilterTabs, 0, 2);
        split.Panel1.Controls.Add(leftPanel);

        var rightPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Padding = new Padding(8, 0, 0, 0)
        };
        rightPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rightPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rightPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        rightPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rightPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));

        _typeLabel.Text = T("chooseEntry");
        _typeLabel.AutoSize = true;
        _typeLabel.Font = new Font(Font, FontStyle.Bold);
        _typeLabel.Margin = new Padding(0, 0, 0, 8);

        _previewBox.Dock = DockStyle.Fill;
        _previewBox.Multiline = true;
        _previewBox.ReadOnly = true;
        _previewBox.ScrollBars = ScrollBars.Both;
        _previewBox.WordWrap = false;
        _previewBox.Font = new Font("Consolas", 10);
        _previewBox.Margin = new Padding(0, 0, 0, 10);

        var navigation = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = new Padding(0, 0, 0, 8)
        };
        _previousButton.AutoSize = true;
        _previousButton.MinimumSize = new Size(88, 34);
        _previousButton.Click += (_, _) => MoveHistory(-1);
        _nextButton.AutoSize = true;
        _nextButton.MinimumSize = new Size(88, 34);
        _nextButton.Click += (_, _) => MoveHistory(1);
        _applyButton.AutoSize = true;
        _applyButton.MinimumSize = new Size(88, 34);
        _applyButton.Click += (_, _) => ApplySelectedEntry();
        navigation.Controls.Add(_previousButton);
        navigation.Controls.Add(_nextButton);
        navigation.Controls.Add(_applyButton);

        var lowerButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = new Padding(0)
        };
        _pinButton.AutoSize = true;
        _pinButton.Click += (_, _) => ToggleSelectedPin();
        lowerButtons.Controls.Add(_pinButton);
        _deleteButton.AutoSize = true;
        _deleteButton.Click += (_, _) => DeleteSelectedEntry();
        _clearButton.AutoSize = true;
        _clearButton.Click += (_, _) => ClearHistory();
        lowerButtons.Controls.Add(_deleteButton);
        lowerButtons.Controls.Add(_clearButton);

        rightPanel.Controls.Add(_typeLabel, 0, 0);
        rightPanel.Controls.Add(navigation, 0, 1);
        rightPanel.Controls.Add(_previewBox, 0, 2);
        rightPanel.Controls.Add(lowerButtons, 0, 3);
        rightPanel.Controls.Add(BuildNotesPanel(), 0, 4);
        split.Panel2.Controls.Add(rightPanel);
        root.Controls.Add(split, 0, 1);

        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            AutoSize = true,
            Margin = new Padding(0, 8, 0, 0)
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 42));
        _helpLabel.AutoSize = true;
        _helpLabel.MaximumSize = new Size(900, 0);
        _helpLabel.ForeColor = SystemColors.GrayText;
        _helpLabel.Margin = new Padding(0, 6, 8, 4);
        _settingsButton.Size = new Size(36, 34);
        _settingsButton.Margin = new Padding(0, 0, 0, 0);
        _settingsButton.Anchor = AnchorStyles.Right;
        _settingsButton.Click += (_, _) => OpenSettings();
        footer.Controls.Add(_helpLabel, 0, 0);
        footer.Controls.Add(_settingsButton, 1, 0);
        root.Controls.Add(footer, 0, 2);

        Controls.Add(root);
        _statusLabel.Spring = true;
        _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
        _privateModeStatusLabel.Alignment = ToolStripItemAlignment.Right;
        _privateModeStatusLabel.TextAlign = ContentAlignment.MiddleRight;
        _privateModeStatusLabel.BorderSides = ToolStripStatusLabelBorderSides.Left;
        _privateModeStatusLabel.Padding = new Padding(8, 0, 4, 0);
        _statusStrip.Items.Add(_statusLabel);
        _statusStrip.Items.Add(_privateModeStatusLabel);
        Controls.Add(_statusStrip);
        ApplyLanguage();
    }

    private void CaptureClipboard()
    {
        if (_privateMode)
            return;

        try
        {
            // Do not record updates ClipCycle itself writes when the user selects an existing
            // history item. Check the owner process first, then use the sequence number as a
            // fallback when Windows reports no clipboard-owner process. This avoids swallowing
            // a new external copy that happens immediately after our own clipboard update.
            string sourceApp = GetClipboardOwnerProcessName();
            bool clipboardOwnedByUs = string.Equals(
                sourceApp, Process.GetCurrentProcess().ProcessName, StringComparison.OrdinalIgnoreCase);
            uint currentSequence = NativeMethods.GetClipboardSequenceNumber();

            if (clipboardOwnedByUs)
            {
                _selfWriteClipboardSequence = null;
                return;
            }

            if (_selfWriteClipboardSequence.HasValue)
            {
                uint ownSequence = _selfWriteClipboardSequence.Value;
                _selfWriteClipboardSequence = null;
                if (currentSequence == ownSequence && string.IsNullOrEmpty(sourceApp)) return;
            }

            ClipboardEntry? entry = TryReadClipboardEntry(out byte[]? imageBytes);
            if (entry is null) return;

            if (_settings.ExclusionsEnabled && IsExcludedApplication(sourceApp))
            {
                UpdateStatus(T("statusExcluded"));
                return;
            }

            entry.SourceApp = sourceApp;
            if (_history.Count > 0 && _history[^1].Fingerprint == entry.Fingerprint)
                return; // avoid adding the same item repeatedly

            if (entry.Kind == "Image" && imageBytes is not null)
            {
                string imagePath = Path.Combine(_imagesDirectory, Guid.NewGuid().ToString("N") + ".png");
                File.WriteAllBytes(imagePath, imageBytes);
                entry.ImagePath = imagePath;
            }

            CleanupExpiredEntries(showStatus: false);
            _history.Add(entry);
            bool newEntryWasKept = true;
            while (_history.Count > MaxHistoryItems)
            {
                // Keep pinned entries; discard the oldest unpinned item first.
                int removeIndex = _history.FindIndex(item => !item.IsPinned && !ReferenceEquals(item, entry));
                if (removeIndex < 0)
                {
                    // Never evict a pinned entry just to make room for a new copy.
                    DeleteStoredImage(entry);
                    _history.Remove(entry);
                    newEntryWasKept = false;
                    break;
                }
                ClipboardEntry removed = _history[removeIndex];
                DeleteStoredImage(removed);
                _history.RemoveAt(removeIndex);
            }

            if (!newEntryWasKept)
            {
                RefreshHistoryList(selectActive: true);
                UpdateStatus(T("historyFullPinned"));
                return;
            }

            _activeIndex = _history.IndexOf(entry);
            SaveHistory();
            RefreshHistoryList(selectActive: true);
            string kind = entry.Kind switch
            {
                "Image" => T("itemsImage").ToLowerInvariant(),
                "Files" => T("itemsFiles").ToLowerInvariant(),
                _ => T("itemsText").ToLowerInvariant()
            };
            UpdateStatus(_settings.Language == "ru" ? "В историю добавлено новое содержимое: " + kind.ToLowerInvariant() + "." : "Added to history: " + kind);
        }
        catch (ExternalException)
        {
            UpdateStatus(_settings.Language == "ru" ? "Буфер обмена временно занят. Попробуйте скопировать ещё раз." : "The clipboard is temporarily busy. Try copying again.");
        }
        catch (Exception ex)
        {
            UpdateStatus((_settings.Language == "ru" ? "Не удалось прочитать буфер обмена: " : "Could not read the clipboard: ") + ex.Message);
        }
    }

    private ClipboardEntry? TryReadClipboardEntry(out byte[]? imageBytes)
    {
        imageBytes = null;

        // Explorer copies files as FileDrop; handle this before text/image formats.
        if (Clipboard.ContainsFileDropList())
        {
            StringCollection collection = Clipboard.GetFileDropList();
            var files = collection.Cast<string>()
                .Where(path => File.Exists(path) || Directory.Exists(path))
                .ToList();
            if (files.Count > 0)
            {
                return new ClipboardEntry
                {
                    Kind = "Files",
                    Files = files,
                    CapturedAt = DateTime.Now,
                    Fingerprint = FingerprintFiles(files)
                };
            }
        }

        if (Clipboard.ContainsImage())
        {
            using Image? image = Clipboard.GetImage();
            if (image is not null)
            {
                using var stream = new MemoryStream();
                image.Save(stream, ImageFormat.Png);
                imageBytes = stream.ToArray();
                return new ClipboardEntry
                {
                    Kind = "Image",
                    CapturedAt = DateTime.Now,
                    Fingerprint = "I:" + Convert.ToHexString(SHA256.HashData(imageBytes))
                };
            }
        }

        if (Clipboard.ContainsText())
        {
            string text = Clipboard.GetText(TextDataFormat.UnicodeText);
            if (string.IsNullOrEmpty(text)) return null;

            return new ClipboardEntry
            {
                Kind = "Text",
                Text = text,
                CapturedAt = DateTime.Now,
                Fingerprint = FingerprintText(text)
            };
        }

        return null;
    }

    private static string FingerprintText(string text) =>
        "T:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private static string FingerprintFiles(IEnumerable<string> files) =>
        "F:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\0", files))));

    private void MoveHistory(int delta)
    {
        List<ClipboardEntry> navigationEntries = GetFilteredEntriesChronological();

        if (navigationEntries.Count == 0)
        {
            UpdateStatus(_history.Count == 0 ? T("statusEmpty") : T("noMatches"));
            return;
        }

        ClipboardEntry? activeEntry = _activeIndex >= 0 && _activeIndex < _history.Count
            ? _history[_activeIndex]
            : null;
        int currentPosition = activeEntry is null ? -1 : navigationEntries.IndexOf(activeEntry);
        if (currentPosition < 0)
            currentPosition = delta >= 0 ? -1 : 0;

        int nextPosition = (currentPosition + delta) % navigationEntries.Count;
        if (nextPosition < 0) nextPosition += navigationEntries.Count;
        int chronologicalIndex = _history.IndexOf(navigationEntries[nextPosition]);
        ActivateEntry(chronologicalIndex, copyToClipboard: true);
    }

    private void ActivateEntry(int chronologicalIndex, bool copyToClipboard)
    {
        if (chronologicalIndex < 0 || chronologicalIndex >= _history.Count) return;

        _activeIndex = chronologicalIndex;
        RefreshHistoryList(selectActive: true);

        if (copyToClipboard)
        {
            try
            {
                PutEntryOnClipboard(_history[_activeIndex]);
                UpdateStatus(string.Format(T("statusSelected"), _activeIndex + 1, _history.Count));
            }
            catch (Exception ex)
            {
                UpdateStatus((_settings.Language == "ru" ? "Не удалось скопировать запись в буфер обмена: " : "Could not restore the item to the clipboard: ") + ex.Message);
            }
        }
    }

    private void PutEntryOnClipboard(ClipboardEntry entry)
    {
        switch (entry.Kind)
        {
            case "Image":
                if (!File.Exists(entry.ImagePath))
                    throw new FileNotFoundException(_settings.Language == "ru" ? "Не найден файл сохранённого изображения." : "The saved image file was not found.");
                using (Image image = Image.FromFile(entry.ImagePath))
                using (var bitmap = new Bitmap(image))
                    Clipboard.SetImage(bitmap);
                break;

            case "Files":
                var paths = new StringCollection();
                paths.AddRange(entry.Files
                    .Where(path => File.Exists(path) || Directory.Exists(path))
                    .ToArray());
                if (paths.Count == 0)
                    throw new FileNotFoundException(_settings.Language == "ru" ? "Исходные файлы больше не существуют или были перемещены." : "The saved files no longer exist.");
                Clipboard.SetFileDropList(paths);
                break;

            default:
                Clipboard.SetText(entry.Text, TextDataFormat.UnicodeText);
                break;
        }

        // Clipboard notifications are delivered after this call returns. Remember the
        // sequence number of our own write so CaptureClipboard can ignore that update.
        _selfWriteClipboardSequence = NativeMethods.GetClipboardSequenceNumber();
    }

    private void ApplySelectedEntry()
    {
        int index = GetSelectedChronologicalIndex();
        if (index >= 0) ActivateEntry(index, copyToClipboard: true);
    }

    private int GetSelectedChronologicalIndex()
    {
        return _historyList.SelectedItem is ClipboardEntry entry ? _history.IndexOf(entry) : -1;
    }

    private void RefreshHistoryList(bool selectActive)
    {
        ClipboardEntry? previousSelection = _historyList.SelectedItem as ClipboardEntry;
        string query = _searchBox.Text.Trim();
        string[] terms = query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        List<ClipboardEntry> filtered = _history
            .Where(entry => MatchesSearch(entry, terms) && MatchesTypeFilter(entry))
            .OrderByDescending(entry => entry.IsPinned)
            .ThenByDescending(entry => entry.CapturedAt)
            .ToList();

        _visibleEntries.Clear();
        _visibleEntries.AddRange(filtered);

        _refreshingHistoryList = true;
        _historyList.BeginUpdate();
        _historyList.Items.Clear();
        foreach (ClipboardEntry entry in _visibleEntries)
            _historyList.Items.Add(entry);
        _historyList.EndUpdate();

        _countLabel.Text = string.Format(T("itemsCount"), _history.Count, MaxHistoryItems);

        ClipboardEntry? target = selectActive && _activeIndex >= 0 && _activeIndex < _history.Count
            ? _history[_activeIndex]
            : previousSelection;
        int targetIndex = target is null ? -1 : _visibleEntries.IndexOf(target);
        if (targetIndex < 0 && _visibleEntries.Count > 0)
            targetIndex = 0;
        _historyList.SelectedIndex = targetIndex;
        _refreshingHistoryList = false;

        if (targetIndex >= 0)
            ShowSelectedPreview();
        else if (_history.Count == 0)
            ShowEmptyPreview();
        else if (_visibleEntries.Count == 0)
        {
            _typeLabel.Text = T("chooseEntry");
            _previewBox.Text = T("noMatches");
        }
        else
            ShowEmptyPreview();

        UpdatePinButton();
    }

    private static bool MatchesSearch(ClipboardEntry entry, IReadOnlyList<string> terms)
    {
        if (terms.Count == 0) return true;

        string content = entry.Kind + " " + entry.Text + " " + string.Join(" ", entry.Files) + " " + entry.SourceApp + " " + entry.CapturedAt.ToString("g");
        foreach (string term in terms)
        {
            if (!content.Contains(term, StringComparison.OrdinalIgnoreCase))
                return false;
        }
        return true;
    }

    private bool MatchesTypeFilter(ClipboardEntry entry)
    {
        string filter = _typeFilterTabs.SelectedTab?.Tag as string ?? "all";
        return filter switch
        {
            "text" => entry.Kind == "Text" && !IsLinkEntry(entry),
            "links" => IsLinkEntry(entry),
            "images" => entry.Kind == "Image",
            "files" => entry.Kind == "Files",
            _ => true
        };
    }

    private List<ClipboardEntry> GetFilteredEntriesChronological()
    {
        string[] terms = _searchBox.Text.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return _history.Where(entry => MatchesSearch(entry, terms) && MatchesTypeFilter(entry)).ToList();
    }

    private static bool IsLinkEntry(ClipboardEntry entry)
    {
        if (entry.Kind != "Text") return false;
        string value = entry.Text.Trim();
        return Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) &&
               (uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
                uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase));
    }

    private void UpdatePinButton()
    {
        ClipboardEntry? selected = _historyList.SelectedItem as ClipboardEntry;
        _pinButton.Enabled = selected is not null;
        _pinButton.Text = selected?.IsPinned == true ? T("unpinSelected") : T("pinSelected");
    }

    private void ToggleSelectedPin()
    {
        int index = GetSelectedChronologicalIndex();
        if (index < 0) return;

        ClipboardEntry entry = _history[index];
        entry.IsPinned = !entry.IsPinned;
        SaveHistory();
        RefreshHistoryList(selectActive: false);
        UpdateStatus(entry.IsPinned ? T("statusPinned") : T("statusUnpinned"));
    }

    private void ShowSelectedPreview()
    {
        int index = GetSelectedChronologicalIndex();
        if (index < 0 || index >= _history.Count)
        {
            ShowEmptyPreview();
            return;
        }

        ClipboardEntry entry = _history[index];
        _typeLabel.Text = entry.Kind switch
        {
            "Image" => string.Format(T("imageType"), entry.CapturedAt.ToString("g")),
            "Files" => string.Format(T("filesType"), entry.Files.Count, entry.CapturedAt.ToString("g")),
            _ => string.Format(T("textType"), entry.CapturedAt.ToString("g"))
        };

        string content = entry.Kind switch
        {
            "Image" => T("imagePreview"),
            "Files" => string.Join(Environment.NewLine, entry.Files),
            _ => entry.Text
        };
        if (!string.IsNullOrWhiteSpace(entry.SourceApp))
            content += Environment.NewLine + Environment.NewLine + string.Format(T("sourceApp"), entry.SourceApp);
        _previewBox.Text = content;
    }

    private void ShowEmptyPreview()
    {
        _typeLabel.Text = T("chooseEntry");
        _previewBox.Text = T("emptyPreview");
    }

    private void DeleteSelectedEntry()
    {
        int index = GetSelectedChronologicalIndex();
        if (index < 0) return;

        DeleteStoredImage(_history[index]);
        _history.RemoveAt(index);

        if (_history.Count == 0)
            _activeIndex = -1;
        else if (index < _activeIndex)
            _activeIndex--;
        else if (index == _activeIndex)
            _activeIndex = Math.Min(index, _history.Count - 1);

        SaveHistory();
        RefreshHistoryList(selectActive: true);
        UpdateStatus(_settings.Language == "ru" ? "Запись удалена." : "Item deleted.");
    }

    private void ClearHistory()
    {
        if (_history.Count == 0) return;

        DialogResult result = MessageBox.Show(
            this,
            T("clearConfirm"),
            T("clearTitle"),
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);
        if (result != DialogResult.Yes) return;

        foreach (ClipboardEntry entry in _history)
            DeleteStoredImage(entry);
        _history.Clear();
        _activeIndex = -1;
        SaveHistory();
        RefreshHistoryList(selectActive: false);
        UpdateStatus(T("statusCleared"));
    }

    private void DeleteStoredImage(ClipboardEntry entry)
    {
        if (entry.Kind != "Image" || string.IsNullOrWhiteSpace(entry.ImagePath)) return;

        try
        {
            string fullPath = Path.GetFullPath(entry.ImagePath);
            string imagesRoot = Path.GetFullPath(_imagesDirectory) + Path.DirectorySeparatorChar;
            if (fullPath.StartsWith(imagesRoot, StringComparison.OrdinalIgnoreCase) && File.Exists(fullPath))
                File.Delete(fullPath);
        }
        catch
        {
            // A stale image file is harmless; do not interrupt history operations.
        }
    }

    private void LoadHistory()
    {
        try
        {
            if (!File.Exists(_historyFile)) return;
            var loaded = JsonSerializer.Deserialize<List<ClipboardEntry>>(File.ReadAllText(_historyFile));
            if (loaded is null) return;

            foreach (ClipboardEntry entry in loaded)
            {
                if (entry.Kind == "Image" && !File.Exists(entry.ImagePath)) continue;
                if (entry.Kind == "Files") entry.Files ??= [];
                if (entry.Fingerprint.Length == 0)
                    entry.Fingerprint = RecalculateFingerprint(entry);
                _history.Add(entry);
            }

            if (_history.Count > MaxHistoryItems)
                _history.RemoveRange(0, _history.Count - MaxHistoryItems);

            _activeIndex = _history.Count - 1;
        }
        catch (Exception ex)
        {
            UpdateStatus((_settings.Language == "ru" ? "Не удалось загрузить историю буфера обмена: " : "Could not load clipboard history: ") + ex.Message);
        }
    }

    private static string RecalculateFingerprint(ClipboardEntry entry) => entry.Kind switch
    {
        "Image" when File.Exists(entry.ImagePath) => "I:" + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(entry.ImagePath))),
        "Files" => FingerprintFiles(entry.Files),
        _ => FingerprintText(entry.Text)
    };

    private void SaveHistory()
    {
        try
        {
            Directory.CreateDirectory(_dataDirectory);
            string json = JsonSerializer.Serialize(_history, new JsonSerializerOptions { WriteIndented = true });
            string tempFile = _historyFile + ".tmp";
            File.WriteAllText(tempFile, json);
            File.Move(tempFile, _historyFile, overwrite: true);
        }
        catch (Exception ex)
        {
            UpdateStatus((_settings.Language == "ru" ? "Не удалось сохранить историю буфера обмена: " : "Could not save clipboard history: ") + ex.Message);
        }
    }

    private void BringWindowToFront()
    {
        if (WindowState == FormWindowState.Minimized)
            WindowState = FormWindowState.Normal;

        ShowInTaskbar = true;
        Show();
        Activate();
        BringToFront();
    }

    private void HideToTray()
    {
        _trayIcon.Visible = true;
        ShowInTaskbar = false;
        Hide();
    }

    private static Icon CreateClipCycleIcon()
    {
        using Stream? resource = typeof(MainForm).Assembly.GetManifestResourceStream("ClipCycle.ClipCycle.ico");
        if (resource is null)
            return (Icon)SystemIcons.Application.Clone();

        using var loadedIcon = new Icon(resource);
        return (Icon)loadedIcon.Clone();
    }

    private void InitializeTrayIcon()
    {
        _trayOpenItem.Click += (_, _) => BringWindowToFront();
        _trayExitItem.Click += (_, _) =>
        {
            _allowExit = true;
            Close();
        };
        _trayMenu.Items.Add(_trayOpenItem);
        _trayMenu.Items.Add(new ToolStripSeparator());
        _trayMenu.Items.Add(_trayExitItem);

        _trayIcon.Icon = CreateClipCycleIcon();
        _trayIcon.ContextMenuStrip = _trayMenu;
        _trayIcon.DoubleClick += (_, _) => BringWindowToFront();
        _trayIcon.Visible = true;
        ApplyLanguage();
    }

    private Control BuildNotesPanel()
    {
        _notesPanel.Dock = DockStyle.Fill;
        _notesPanel.BorderStyle = BorderStyle.FixedSingle;
        _notesPanel.Padding = new Padding(9);
        _notesPanel.Margin = new Padding(0, 7, 0, 0);

        var notesLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        notesLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        notesLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _notesTitle.AutoSize = true;
        _notesTitle.Font = new Font("Segoe UI", 9, FontStyle.Bold);
        _notesTitle.ForeColor = Color.FromArgb(92, 75, 35);
        _notesTitle.Margin = new Padding(0, 0, 0, 3);
        _notesInstructions.Dock = DockStyle.Fill;
        _notesInstructions.AutoSize = false;
        _notesInstructions.Font = new Font("Segoe UI", 8.5f);
        _notesInstructions.ForeColor = Color.FromArgb(74, 63, 39);
        _notesInstructions.Margin = new Padding(0);
        _notesInstructions.Padding = new Padding(0);
        notesLayout.Controls.Add(_notesTitle, 0, 0);
        notesLayout.Controls.Add(_notesInstructions, 0, 1);
        _notesPanel.Controls.Add(notesLayout);
        return _notesPanel;
    }

    private void ApplyTheme()
    {
        ThemePalette palette = ThemeManager.Resolve(_settings.Theme);
        ThemeManager.ApplyControlTree(this, palette);

        _notesPanel.BackColor = palette.NotesBackground;
        _notesPanel.ForeColor = palette.NotesText;
        _notesPanel.Padding = new Padding(9);
        _notesTitle.ForeColor = palette.NotesTitle;
        _notesTitle.BackColor = Color.Transparent;
        _notesInstructions.ForeColor = palette.NotesText;
        _notesInstructions.BackColor = Color.Transparent;
        _helpLabel.ForeColor = palette.Muted;
        _countLabel.ForeColor = palette.Muted;
        _statusStrip.BackColor = palette.StatusBackground;
        _statusStrip.ForeColor = palette.StatusText;
        ThemeManager.ApplyToolStrip(_statusStrip, palette);
        ThemeManager.ApplyToolStrip(_trayMenu, palette);
        _privateModeStatusLabel.ForeColor = _privateMode ? Color.OrangeRed : palette.Muted;
        _settingsButton.Invalidate();
        Invalidate(true);
    }

    private void TogglePrivateMode()
    {
        _privateMode = !_privateMode;
        UpdatePrivateModeVisuals();
        UpdateStatus(_privateMode ? T("statusPrivateOn") : T("statusPrivateOff"));
    }

    private void UpdatePrivateModeVisuals()
    {
        if (_privateModeStatusLabel.GetCurrentParent() is not null)
            _privateModeStatusLabel.Text = T(_privateMode ? "privateStatusOn" : "privateStatusOff");
        _privateModeStatusLabel.ForeColor = _privateMode ? Color.OrangeRed : ThemeManager.Resolve(_settings.Theme).Muted;
        if (_trayIcon.Visible)
        {
            string suffix = _privateMode ? (_settings.Language == "ru" ? " · ПРИВАТНЫЙ РЕЖИМ" : " · PRIVATE MODE") : string.Empty;
            string baseText = _settings.Language == "ru" ? "ClipCycle — история буфера обмена" : "ClipCycle — Clipboard History";
            _trayIcon.Text = baseText + suffix;
        }

        UpdateNotesText();
    }

    private void UpdateNotesText()
    {
        string privateState = _privateMode
            ? (_settings.Language == "ru" ? "ВКЛЮЧЁН" : "ON")
            : (_settings.Language == "ru" ? "ВЫКЛЮЧЕН" : "OFF");
        string quickPickerShortcut = _settings.QuickPicker.ToDisplayString(_settings.Language);
        string quickPickerLine = _settings.QuickPickerEnabled
            ? string.Format(T("quickPickerNoteOn"), quickPickerShortcut)
            : string.Format(T("quickPickerNoteOff"), quickPickerShortcut);
        _notesInstructions.Text = string.Format(
            T("notesBody"),
            _settings.Previous.ToDisplayString(_settings.Language),
            _settings.Next.ToDisplayString(_settings.Language),
            _settings.ShowWindow.ToDisplayString(_settings.Language),
            _settings.PrivateMode.ToDisplayString(_settings.Language),
            privateState,
            quickPickerLine);
    }

    private void ApplyLanguage()
    {
        _titleLabel.Text = T("windowHeading");
        _listHeading.Text = T("listHeading");
        _previousButton.Text = T("previous");
        _nextButton.Text = T("next");
        _applyButton.Text = T("copySelected");
        _deleteButton.Text = T("deleteSelected");
        _clearButton.Text = T("clearHistory");
        _helpLabel.Text = T("help");
        _notesTitle.Text = T("notesTitle");
        UpdateNotesText();
        _trayOpenItem.Text = T("trayOpen");
        _trayExitItem.Text = T("trayExit");
        _toolTip.SetToolTip(_settingsButton, T("settings"));
        _searchBox.PlaceholderText = T("searchPlaceholder");
        PopulateTypeFilter();
        _statusLabel.Text = T("statusReady");
        UpdatePrivateModeVisuals();
        RefreshHistoryList(selectActive: true);
    }

    private void PopulateTypeFilter()
    {
        _populatingTypeFilter = true;
        if (_typeFilterTabs.TabPages.Count == 5)
        {
            _typeFilterTabs.TabPages[0].Text = T("filterAll");
            _typeFilterTabs.TabPages[1].Text = T("filterText");
            _typeFilterTabs.TabPages[2].Text = T("filterLinks");
            _typeFilterTabs.TabPages[3].Text = T("filterImages");
            _typeFilterTabs.TabPages[4].Text = T("filterFiles");
        }
        _populatingTypeFilter = false;
        MoveHistoryListToSelectedFilterTab();
    }

    private void MoveHistoryListToSelectedFilterTab()
    {
        TabPage? selectedPage = _typeFilterTabs.SelectedTab;
        if (selectedPage is null || ReferenceEquals(_historyList.Parent, selectedPage)) return;
        _historyList.Parent?.Controls.Remove(_historyList);
        selectedPage.Controls.Add(_historyList);
        _historyList.Dock = DockStyle.Fill;
    }

    private string GetClipboardOwnerProcessName()
    {
        try
        {
            IntPtr owner = NativeMethods.GetClipboardOwner();
            if (owner == IntPtr.Zero) return string.Empty;
            NativeMethods.GetWindowThreadProcessId(owner, out uint processId);
            if (processId == 0) return string.Empty;
            using Process process = Process.GetProcessById((int)processId);
            return process.ProcessName;
        }
        catch
        {
            return string.Empty;
        }
    }

    private bool IsExcludedApplication(string processName)
    {
        if (string.IsNullOrWhiteSpace(processName)) return false;
        string normalized = Path.GetFileNameWithoutExtension(processName.Trim());
        return _settings.ExcludedApps.Any(app =>
            string.Equals(Path.GetFileNameWithoutExtension(app), normalized, StringComparison.OrdinalIgnoreCase));
    }

    private void CleanupExpiredEntries(bool showStatus)
    {
        int days = _settings.RetentionDays;
        if (days <= 0 || _history.Count == 0) return;

        DateTime cutoff = DateTime.Now.AddDays(-days);
        ClipboardEntry? active = _activeIndex >= 0 && _activeIndex < _history.Count ? _history[_activeIndex] : null;
        List<ClipboardEntry> expired = _history
            .Where(entry => !entry.IsPinned && entry.CapturedAt < cutoff)
            .ToList();
        if (expired.Count == 0) return;

        foreach (ClipboardEntry entry in expired)
            DeleteStoredImage(entry);
        _history.RemoveAll(entry => expired.Contains(entry));
        _activeIndex = active is null ? _history.Count - 1 : _history.IndexOf(active);
        if (_activeIndex < 0 && _history.Count > 0) _activeIndex = _history.Count - 1;
        SaveHistory();
        RefreshHistoryList(selectActive: true);
        if (showStatus)
            UpdateStatus(string.Format(T("statusExpired"), expired.Count));
    }

    private void ShowQuickPicker()
    {
        if (!_settings.QuickPickerEnabled) return;
        if (_quickPickerForm is { IsDisposed: false })
        {
            _quickPickerForm.Activate();
            return;
        }

        _quickPickerForm = new QuickPickerForm(
            _history,
            _settings.Language,
            _settings.Theme,
            entry =>
            {
                int index = _history.IndexOf(entry);
                if (index >= 0)
                    ActivateEntry(index, copyToClipboard: true);
            });
        _quickPickerForm.FormClosed += (_, _) => _quickPickerForm = null;
        _quickPickerForm.Show();
    }

    private void ExportBackup(IWin32Window owner)
    {
        using var dialog = new SaveFileDialog
        {
            Title = T("exportDialog"),
            Filter = "ClipCycle backup (*.zip)|*.zip",
            DefaultExt = "zip",
            AddExtension = true,
            FileName = "ClipCycle-backup-" + DateTime.Now.ToString("yyyyMMdd") + ".zip"
        };
        if (dialog.ShowDialog(owner) != DialogResult.OK) return;

        try
        {
            BackupService.Export(dialog.FileName, _history, _settings);
            MessageBox.Show(owner, T("backupSaved"), T("backupTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(owner, T("backupError") + ex.Message, T("backupTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void RestoreBackup(IWin32Window owner)
    {
        using var dialog = new OpenFileDialog
        {
            Title = T("importDialog"),
            Filter = "ClipCycle backup (*.zip)|*.zip",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(owner) != DialogResult.OK) return;
        if (MessageBox.Show(owner, T("backupRestoreConfirm"), T("backupTitle"),
            MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        try
        {
            BackupRestoreResult restored = BackupService.Restore(dialog.FileName, _imagesDirectory);
            foreach (ClipboardEntry oldEntry in _history)
                DeleteStoredImage(oldEntry);

            _history.Clear();
            _history.AddRange(restored.Entries);
            _activeIndex = _history.Count - 1;
            SaveHistory();
            RefreshHistoryList(selectActive: true);

            // The Settings dialog is still open; keep global hotkeys released until it closes.
            bool settingsApplied = TryApplySettings(restored.Settings, out string settingsError, registerHotkeys: false);
            if (settingsApplied && owner is SettingsForm settingsForm)
                settingsForm.LoadRestoredSettings(_settings);
            if (!settingsApplied)
                MessageBox.Show(owner, T("backupRestored") + Environment.NewLine + settingsError,
                    T("backupTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            else
                MessageBox.Show(owner, T("backupRestored"), T("backupTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(owner, T("backupError") + ex.Message, T("backupTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OpenSettings()
    {
        AppSettings settingsBeforeDialog = _settings.Clone();
        // Release current global shortcuts while the dialog captures a replacement combination.
        UnregisterHotkeys();
        using var dialog = new SettingsForm(_settings, ExportBackup, RestoreBackup);
        DialogResult result = dialog.ShowDialog(this);

        if (result != DialogResult.OK || dialog.ResultSettings is null)
        {
            RegisterHotkeys(showWarning: true);
            return;
        }

        if (!TryApplySettings(dialog.ResultSettings, out string error, hotkeyConflictFallback: settingsBeforeDialog))
        {
            MessageBox.Show(this, error, T("settingsTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private bool TryApplySettings(
        AppSettings candidate,
        out string error,
        bool registerHotkeys = true,
        AppSettings? hotkeyConflictFallback = null)
    {
        error = string.Empty;
        candidate.Language = candidate.Language == "ru" ? "ru" : "en";
        candidate.Theme = ThemeManager.Normalize(candidate.Theme);
        AppSettings previous = _settings.Clone();

        UnregisterHotkeys();
        _settings = candidate.Clone();
        if (IsHandleCreated && registerHotkeys)
        {
            List<string> failures = RegisterHotkeys(showWarning: false);
            if (failures.Count > 0)
            {
                UnregisterHotkeys();
                _settings = (hotkeyConflictFallback ?? previous).Clone();
                RegisterHotkeys(showWarning: false);
                error = T("hotkeyConflict");
                ApplyLanguage();
                return false;
            }
        }

        SaveSettings();
        ApplyLanguage();
        ApplyTheme();
        CleanupExpiredEntries(showStatus: false);
        if (candidate.QuickPickerEnabled && !previous.QuickPickerEnabled)
            UpdateStatus(string.Format(T("quickPickerEnabledStatus"), _settings.QuickPicker.ToDisplayString(_settings.Language)));
        else if (!candidate.QuickPickerEnabled && previous.QuickPickerEnabled)
            UpdateStatus(T("quickPickerDisabledStatus"));
        return true;
    }

    private List<string> RegisterHotkeys(bool showWarning)
    {
        var failed = new List<string>();
        _previousHotkeyRegistered = NativeMethods.RegisterHotKey(
            Handle, HotkeyPrevious, _settings.Previous.Modifiers | NativeMethods.ModNoRepeat, _settings.Previous.VirtualKey);
        _nextHotkeyRegistered = NativeMethods.RegisterHotKey(
            Handle, HotkeyNext, _settings.Next.Modifiers | NativeMethods.ModNoRepeat, _settings.Next.VirtualKey);
        _showHotkeyRegistered = NativeMethods.RegisterHotKey(
            Handle, HotkeyShowWindow, _settings.ShowWindow.Modifiers | NativeMethods.ModNoRepeat, _settings.ShowWindow.VirtualKey);
        _privateModeHotkeyRegistered = NativeMethods.RegisterHotKey(
            Handle, HotkeyPrivateMode, _settings.PrivateMode.Modifiers | NativeMethods.ModNoRepeat, _settings.PrivateMode.VirtualKey);
        _quickPickerHotkeyRegistered = _settings.QuickPickerEnabled && NativeMethods.RegisterHotKey(
            Handle, HotkeyQuickPicker, _settings.QuickPicker.Modifiers | NativeMethods.ModNoRepeat, _settings.QuickPicker.VirtualKey);

        if (!_previousHotkeyRegistered) failed.Add(_settings.Previous.ToDisplayString(_settings.Language));
        if (!_nextHotkeyRegistered) failed.Add(_settings.Next.ToDisplayString(_settings.Language));
        if (!_showHotkeyRegistered) failed.Add(_settings.ShowWindow.ToDisplayString(_settings.Language));
        if (!_privateModeHotkeyRegistered) failed.Add(_settings.PrivateMode.ToDisplayString(_settings.Language));
        if (_settings.QuickPickerEnabled && !_quickPickerHotkeyRegistered) failed.Add(_settings.QuickPicker.ToDisplayString(_settings.Language));

        _hotkeyRegistrationFailures.Clear();
        _hotkeyRegistrationFailures.AddRange(failed);

        if (showWarning && failed.Count > 0)
            UpdateStatus(GetHotkeyRegistrationWarning());

        return failed;
    }

    private string GetHotkeyRegistrationWarning()
    {
        return _settings.Language == "ru"
            ? "Не удалось зарегистрировать сочетания клавиш: " + string.Join(", ", _hotkeyRegistrationFailures) + ". Возможно, они уже используются другой программой. Откройте настройки и выберите другие сочетания."
            : "Could not register these shortcuts: " + string.Join(", ", _hotkeyRegistrationFailures) + ". They may already be in use. Open Settings to change them.";
    }

    private void UnregisterHotkeys()
    {
        if (!IsHandleCreated) return;
        if (_previousHotkeyRegistered) NativeMethods.UnregisterHotKey(Handle, HotkeyPrevious);
        if (_nextHotkeyRegistered) NativeMethods.UnregisterHotKey(Handle, HotkeyNext);
        if (_showHotkeyRegistered) NativeMethods.UnregisterHotKey(Handle, HotkeyShowWindow);
        if (_privateModeHotkeyRegistered) NativeMethods.UnregisterHotKey(Handle, HotkeyPrivateMode);
        if (_quickPickerHotkeyRegistered) NativeMethods.UnregisterHotKey(Handle, HotkeyQuickPicker);
        _previousHotkeyRegistered = false;
        _nextHotkeyRegistered = false;
        _showHotkeyRegistered = false;
        _privateModeHotkeyRegistered = false;
        _quickPickerHotkeyRegistered = false;
    }

    private AppSettings LoadSettings()
    {
        try
        {
            if (!File.Exists(_settingsFile)) return AppSettings.CreateDefault();
            AppSettings? loaded = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_settingsFile));
            if (loaded is null) return AppSettings.CreateDefault();
            loaded.Language = loaded.Language == "ru" ? "ru" : "en";
            loaded.Theme = ThemeManager.Normalize(loaded.Theme);
            loaded.Previous ??= AppSettings.CreateDefault().Previous;
            loaded.Next ??= AppSettings.CreateDefault().Next;
            loaded.ShowWindow ??= AppSettings.CreateDefault().ShowWindow;
            loaded.PrivateMode ??= AppSettings.CreateDefault().PrivateMode;
            loaded.QuickPicker ??= AppSettings.CreateDefault().QuickPicker;
            loaded.ExcludedApps ??= [];
            loaded.ExcludedApps = loaded.ExcludedApps.Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => Path.GetFileNameWithoutExtension(value.Trim()))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (loaded.RetentionDays is not (0 or 1 or 7 or 30 or 90 or 365)) loaded.RetentionDays = 30;
            if (loaded.Previous.VirtualKey == 0 || loaded.Next.VirtualKey == 0 || loaded.ShowWindow.VirtualKey == 0 ||
                loaded.PrivateMode.VirtualKey == 0 || loaded.QuickPicker.VirtualKey == 0)
                return AppSettings.CreateDefault();
            return loaded;
        }
        catch
        {
            return AppSettings.CreateDefault();
        }
    }

    private void SaveSettings()
    {
        try
        {
            Directory.CreateDirectory(_dataDirectory);
            string json = System.Text.Json.JsonSerializer.Serialize(_settings, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
            string tempFile = _settingsFile + ".tmp";
            File.WriteAllText(tempFile, json);
            File.Move(tempFile, _settingsFile, overwrite: true);
        }
        catch (Exception ex)
        {
            UpdateStatus((_settings.Language == "ru" ? "Не удалось сохранить настройки: " : "Could not save settings: ") + ex.Message);
        }
    }

    private string T(string key) => UiText.Get(_settings.Language, key);

    private void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (_settings.Theme != "system" || IsDisposed || !IsHandleCreated)
            return;

        // SystemEvents can be raised on a non-UI thread. Marshal theme changes to the form thread.
        try
        {
            BeginInvoke((Action)(() =>
            {
                if (!IsDisposed && _settings.Theme == "system")
                    ApplyTheme();
            }));
        }
        catch (InvalidOperationException)
        {
            // The window may be closing or disposed while Windows broadcasts a preference change.
        }
    }

    private void UpdateStatus(string message)
    {
        if (_statusLabel.GetCurrentParent() is null) return;
        _statusLabel.Text = message;
    }
}
