using System.Drawing;
using System.Windows.Forms;

namespace ClipCycle;

public sealed class SettingsForm : Form
{
    private readonly AppSettings _working;
    private readonly Action<IWin32Window> _exportBackup;
    private readonly Action<IWin32Window> _restoreBackup;

    private readonly TabControl _tabs = new();
    private readonly TabPage _generalPage = new();
    private readonly TabPage _shortcutsPage = new();
    private readonly TabPage _capturePage = new();
    private readonly TabPage _backupPage = new();

    private readonly Label _hotkeysTitle = new();
    private readonly Label _previousLabel = new();
    private readonly Label _nextLabel = new();
    private readonly Label _showLabel = new();
    private readonly Label _privateModeLabel = new();
    private readonly Label _quickPickerLabel = new();
    private readonly Label _hintLabel = new();
    private readonly Label _languageLabel = new();
    private readonly Label _themeLabel = new();
    private readonly Label _retentionLabel = new();
    private readonly Label _appNameHint = new();
    private readonly Label _exclusionExplanation = new();
    private readonly Label _retentionHint = new();
    private readonly Label _backupDescription = new();
    private readonly GroupBox _exclusionsGroup = new();
    private readonly GroupBox _retentionGroup = new();

    private readonly ComboBox _languageCombo = new();
    private readonly ComboBox _themeCombo = new();
    private readonly ComboBox _retentionCombo = new();
    private readonly Button _previousButton = new();
    private readonly Button _nextButton = new();
    private readonly Button _showButton = new();
    private readonly Button _privateModeButton = new();
    private readonly Button _quickPickerButton = new();
    private readonly Button _resetButton = new();
    private readonly Button _saveButton = new();
    private readonly Button _cancelButton = new();
    private readonly CheckBox _quickPickerEnabled = new();
    private readonly CheckBox _exclusionsEnabled = new();
    private readonly TextBox _appNameBox = new();
    private readonly ListBox _excludedAppsList = new();
    private readonly Button _addAppButton = new();
    private readonly Button _removeAppButton = new();
    private readonly Button _exportButton = new();
    private readonly Button _restoreButton = new();

    private string? _capturingAction;

    public AppSettings? ResultSettings { get; private set; }

    public SettingsForm(
        AppSettings settings,
        Action<IWin32Window> exportBackup,
        Action<IWin32Window> restoreBackup)
    {
        _working = settings.Clone();
        _working.Theme = ThemeManager.Normalize(_working.Theme);
        _exportBackup = exportBackup;
        _restoreBackup = restoreBackup;

        Text = UiText.Get(_working.Language, "settingsTitle");
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        KeyPreview = true;
        ClientSize = new Size(740, 640);
        MinimumSize = new Size(740, 640);
        Font = new Font("Segoe UI", 9F);

        BuildLayout();
        ApplyLanguage();
        LoadWorkingValues();
        UpdateHotkeyButtons();
        ApplyThemePreview();

        KeyDown += HandleCaptureKeyDown;

        _languageCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_languageCombo.SelectedItem is LanguageChoice choice)
            {
                _working.Language = choice.Code;
                ApplyLanguage();
                UpdateHotkeyButtons();
            }
        };
        _themeCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_themeCombo.SelectedItem is ThemeChoice choice)
            {
                _working.Theme = choice.Code;
                ApplyThemePreview();
            }
        };
        _retentionCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_retentionCombo.SelectedItem is RetentionChoice choice)
                _working.RetentionDays = choice.Days;
        };
        _quickPickerEnabled.CheckedChanged += (_, _) => _working.QuickPickerEnabled = _quickPickerEnabled.Checked;
        _exclusionsEnabled.CheckedChanged += (_, _) =>
        {
            _working.ExclusionsEnabled = _exclusionsEnabled.Checked;
            UpdateExclusionControls();
        };

        _addAppButton.Click += (_, _) => AddExcludedApp();
        _appNameBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                AddExcludedApp();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        };
        _removeAppButton.Click += (_, _) =>
        {
            if (_excludedAppsList.SelectedItem is string app)
            {
                _excludedAppsList.Items.Remove(app);
                SyncExcludedApps();
            }
        };

        _resetButton.Click += (_, _) =>
        {
            AppSettings defaults = AppSettings.CreateDefault();
            _working.Previous = defaults.Previous;
            _working.Next = defaults.Next;
            _working.ShowWindow = defaults.ShowWindow;
            _working.PrivateMode = defaults.PrivateMode;
            _working.QuickPicker = defaults.QuickPicker;
            _capturingAction = null;
            UpdateHotkeyButtons();
        };
        _exportButton.Click += (_, _) => _exportBackup(this);
        _restoreButton.Click += (_, _) => _restoreBackup(this);
        _saveButton.Click += (_, _) => SaveAndClose();
        _cancelButton.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12),
            ColumnCount = 1,
            RowCount = 2
        };
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

        _tabs.Dock = DockStyle.Fill;
        _tabs.TabPages.AddRange([_generalPage, _shortcutsPage, _capturePage, _backupPage]);
        root.Controls.Add(_tabs, 0, 0);

        BuildGeneralPage();
        BuildShortcutsPage();
        BuildCapturePage();
        BuildBackupPage();

        var bottom = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 8, 0, 0)
        };
        _saveButton.AutoSize = true;
        _cancelButton.AutoSize = true;
        bottom.Controls.Add(_saveButton);
        bottom.Controls.Add(_cancelButton);
        root.Controls.Add(bottom, 0, 1);

        Controls.Add(root);
    }

    private void BuildGeneralPage()
    {
        _generalPage.AutoScroll = true;
        _generalPage.AutoScrollMargin = new Size(12, 12);
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Padding = new Padding(16),
            ColumnCount = 2,
            RowCount = 2,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };
        for (int i = 0; i < 2; i++)
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 230));

        _languageLabel.AutoSize = true;
        _languageLabel.Anchor = AnchorStyles.Left;
        layout.Controls.Add(_languageLabel, 0, 0);
        ConfigureCombo(_languageCombo);
        _languageCombo.Items.Add(new LanguageChoice("en", "English"));
        _languageCombo.Items.Add(new LanguageChoice("ru", "Русский"));
        layout.Controls.Add(_languageCombo, 1, 0);

        _themeLabel.AutoSize = true;
        _themeLabel.Anchor = AnchorStyles.Left;
        layout.Controls.Add(_themeLabel, 0, 1);
        ConfigureCombo(_themeCombo);
        _themeCombo.Items.Add(new ThemeChoice("light", "Light"));
        _themeCombo.Items.Add(new ThemeChoice("dark", "Dark"));
        _themeCombo.Items.Add(new ThemeChoice("system", "System"));
        layout.Controls.Add(_themeCombo, 1, 1);

        _generalPage.Controls.Add(layout);
    }

    private void BuildShortcutsPage()
    {
        _shortcutsPage.AutoScroll = true;
        _shortcutsPage.AutoScrollMargin = new Size(12, 12);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(16),
            ColumnCount = 2,
            RowCount = 9,
            GrowStyle = TableLayoutPanelGrowStyle.FixedSize
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 250));
        // Fixed-height action rows prevent the shortcut buttons from drifting or
        // stretching vertically as the tab recalculates its AutoSize layout.
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        for (int i = 1; i <= 5; i++)
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _hotkeysTitle.AutoSize = true;
        _hotkeysTitle.Font = new Font(Font, FontStyle.Bold);
        _hotkeysTitle.Margin = new Padding(0, 0, 0, 12);
        layout.Controls.Add(_hotkeysTitle, 0, 0);
        layout.SetColumnSpan(_hotkeysTitle, 2);

        ConfigureActionRow(layout, 1, _previousLabel, _previousButton, "Previous");
        ConfigureActionRow(layout, 2, _nextLabel, _nextButton, "Next");
        ConfigureActionRow(layout, 3, _showLabel, _showButton, "ShowWindow");
        ConfigureActionRow(layout, 4, _privateModeLabel, _privateModeButton, "PrivateMode");
        ConfigureActionRow(layout, 5, _quickPickerLabel, _quickPickerButton, "QuickPicker");

        _quickPickerEnabled.AutoSize = true;
        _quickPickerEnabled.Anchor = AnchorStyles.Left;
        _quickPickerEnabled.Margin = new Padding(0, 8, 0, 4);
        layout.Controls.Add(_quickPickerEnabled, 0, 6);
        layout.SetColumnSpan(_quickPickerEnabled, 2);

        _hintLabel.AutoSize = true;
        _hintLabel.MaximumSize = new Size(650, 0);
        _hintLabel.Margin = new Padding(0, 14, 0, 12);
        layout.Controls.Add(_hintLabel, 0, 7);
        layout.SetColumnSpan(_hintLabel, 2);
        _resetButton.AutoSize = true;
        _resetButton.MinimumSize = new Size(150, 34);
        _resetButton.Anchor = AnchorStyles.Left;
        layout.Controls.Add(_resetButton, 0, 8);
        layout.SetColumnSpan(_resetButton, 2);

        _shortcutsPage.Controls.Add(layout);
    }

    private void BuildCapturePage()
    {
        _capturePage.AutoScroll = true;
        _capturePage.AutoScrollMargin = new Size(12, 12);

        var pageLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(14),
            ColumnCount = 1,
            RowCount = 2
        };
        pageLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        pageLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        pageLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _exclusionsGroup.Dock = DockStyle.Top;
        _exclusionsGroup.AutoSize = true;
        _exclusionsGroup.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _exclusionsGroup.Padding = new Padding(12);
        _exclusionsGroup.Margin = new Padding(0, 0, 0, 14);
        _exclusionsGroup.Width = 660;
        var exclusionsLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(4)
        };
        exclusionsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 4; i++)
            exclusionsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _exclusionsEnabled.AutoSize = true;
        _exclusionsEnabled.Margin = new Padding(0, 0, 0, 4);
        exclusionsLayout.Controls.Add(_exclusionsEnabled, 0, 0);

        _exclusionExplanation.AutoSize = true;
        _exclusionExplanation.MaximumSize = new Size(600, 0);
        _exclusionExplanation.Margin = new Padding(0, 0, 0, 10);
        exclusionsLayout.Controls.Add(_exclusionExplanation, 0, 1);

        _appNameHint.AutoSize = true;
        _appNameHint.Margin = new Padding(0, 0, 0, 5);
        exclusionsLayout.Controls.Add(_appNameHint, 0, 2);

        var listPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 178,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 4)
        };
        listPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        listPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        _excludedAppsList.Dock = DockStyle.Fill;
        _excludedAppsList.IntegralHeight = false;
        _excludedAppsList.Margin = new Padding(0, 0, 8, 0);
        listPanel.Controls.Add(_excludedAppsList, 0, 0);

        var appActions = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(2, 0, 0, 0)
        };
        appActions.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        appActions.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        appActions.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        _appNameBox.Dock = DockStyle.Fill;
        _addAppButton.Dock = DockStyle.Fill;
        _removeAppButton.Dock = DockStyle.Fill;
        appActions.Controls.Add(_appNameBox, 0, 0);
        appActions.Controls.Add(_addAppButton, 0, 1);
        appActions.Controls.Add(_removeAppButton, 0, 2);
        listPanel.Controls.Add(appActions, 1, 0);
        exclusionsLayout.Controls.Add(listPanel, 0, 3);
        _exclusionsGroup.Controls.Add(exclusionsLayout);
        pageLayout.Controls.Add(_exclusionsGroup, 0, 0);

        _retentionGroup.Dock = DockStyle.Top;
        _retentionGroup.AutoSize = true;
        _retentionGroup.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _retentionGroup.Padding = new Padding(12);
        _retentionGroup.Width = 660;
        var retentionLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(4)
        };
        retentionLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 3; i++)
            retentionLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _retentionLabel.AutoSize = true;
        _retentionLabel.Margin = new Padding(0, 0, 0, 6);
        retentionLayout.Controls.Add(_retentionLabel, 0, 0);
        ConfigureCombo(_retentionCombo);
        _retentionCombo.Dock = DockStyle.None;
        _retentionCombo.Width = 210;
        _retentionCombo.Anchor = AnchorStyles.Left;
        _retentionCombo.Margin = new Padding(0, 0, 0, 6);
        _retentionCombo.Items.Add(new RetentionChoice(0, "Never"));
        _retentionCombo.Items.Add(new RetentionChoice(1, "1 day"));
        _retentionCombo.Items.Add(new RetentionChoice(7, "7 days"));
        _retentionCombo.Items.Add(new RetentionChoice(30, "30 days"));
        _retentionCombo.Items.Add(new RetentionChoice(90, "90 days"));
        _retentionCombo.Items.Add(new RetentionChoice(365, "365 days"));
        retentionLayout.Controls.Add(_retentionCombo, 0, 1);
        _retentionHint.AutoSize = true;
        _retentionHint.MaximumSize = new Size(600, 0);
        retentionLayout.Controls.Add(_retentionHint, 0, 2);
        _retentionGroup.Controls.Add(retentionLayout);
        pageLayout.Controls.Add(_retentionGroup, 0, 1);

        _capturePage.Controls.Add(pageLayout);
    }

    private void BuildBackupPage()
    {
        _backupPage.AutoScroll = true;
        _backupPage.AutoScrollMargin = new Size(12, 12);
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Padding = new Padding(18),
            ColumnCount = 1,
            RowCount = 4,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };
        for (int i = 0; i < 4; i++)
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _backupDescription.AutoSize = true;
        _backupDescription.MaximumSize = new Size(570, 0);
        _backupDescription.Margin = new Padding(0, 0, 0, 18);
        layout.Controls.Add(_backupDescription, 0, 0);

        _exportButton.AutoSize = true;
        _exportButton.MinimumSize = new Size(180, 36);
        _exportButton.Anchor = AnchorStyles.Left;
        layout.Controls.Add(_exportButton, 0, 1);
        _restoreButton.AutoSize = true;
        _restoreButton.MinimumSize = new Size(180, 36);
        _restoreButton.Anchor = AnchorStyles.Left;
        _restoreButton.Margin = new Padding(0, 10, 0, 0);
        layout.Controls.Add(_restoreButton, 0, 2);

        _backupPage.Controls.Add(layout);
    }

    private static void ConfigureCombo(ComboBox combo)
    {
        combo.DropDownStyle = ComboBoxStyle.DropDownList;
        combo.Dock = DockStyle.Fill;
    }

    private void ConfigureActionRow(TableLayoutPanel root, int row, Label label, Button button, string action)
    {
        label.AutoSize = false;
        label.Dock = DockStyle.Fill;
        label.TextAlign = ContentAlignment.MiddleLeft;
        label.Margin = new Padding(0, 0, 10, 0);
        label.AutoEllipsis = true;

        button.AutoSize = false;
        button.Dock = DockStyle.Fill;
        button.Margin = new Padding(0, 5, 0, 5);
        button.MinimumSize = new Size(0, 32);
        button.TextAlign = ContentAlignment.MiddleCenter;
        button.Click += (_, _) => BeginCapture(action);

        root.Controls.Add(label, 0, row);
        root.Controls.Add(button, 1, row);
    }

    private void LoadWorkingValues()
    {
        _languageCombo.SelectedIndex = _working.Language == "ru" ? 1 : 0;
        _themeCombo.SelectedIndex = _working.Theme switch { "light" => 0, "dark" => 1, _ => 2 };
        _quickPickerEnabled.Checked = _working.QuickPickerEnabled;
        _exclusionsEnabled.Checked = _working.ExclusionsEnabled;
        _excludedAppsList.Items.Clear();
        foreach (string app in _working.ExcludedApps.OrderBy(value => value, StringComparer.OrdinalIgnoreCase))
            _excludedAppsList.Items.Add(app);
        int retentionIndex = _retentionCombo.Items.Cast<RetentionChoice>().ToList().FindIndex(choice => choice.Days == _working.RetentionDays);
        _retentionCombo.SelectedIndex = retentionIndex >= 0 ? retentionIndex : 3;
        UpdateExclusionControls();
    }

    private void ApplyLanguage()
    {
        string lang = _working.Language;
        Text = UiText.Get(lang, "settingsTitle");
        _generalPage.Text = UiText.Get(lang, "generalTab");
        _shortcutsPage.Text = UiText.Get(lang, "shortcutsTab");
        _capturePage.Text = UiText.Get(lang, "captureTab");
        _exclusionsGroup.Text = UiText.Get(lang, "exclusionsGroup");
        _retentionGroup.Text = UiText.Get(lang, "retentionGroup");
        _backupPage.Text = UiText.Get(lang, "backupTab");
        _hotkeysTitle.Text = UiText.Get(lang, "hotkeys");
        _previousLabel.Text = UiText.Get(lang, "previousAction");
        _nextLabel.Text = UiText.Get(lang, "nextAction");
        _showLabel.Text = UiText.Get(lang, "showAction");
        _privateModeLabel.Text = UiText.Get(lang, "privateAction");
        _quickPickerLabel.Text = UiText.Get(lang, "quickPickerAction");
        _hintLabel.Text = UiText.Get(lang, "captureHint");
        _languageLabel.Text = UiText.Get(lang, "language");
        _themeLabel.Text = UiText.Get(lang, "theme");
        _quickPickerEnabled.Text = UiText.Get(lang, "quickPickerEnabled");
        _exclusionsEnabled.Text = UiText.Get(lang, "excludeAppsEnabled");
        _exclusionExplanation.Text = UiText.Get(lang, "exclusionExplanation");
        _appNameHint.Text = UiText.Get(lang, "appNameHint");
        _addAppButton.Text = UiText.Get(lang, "addApp");
        _removeAppButton.Text = UiText.Get(lang, "removeApp");
        _retentionLabel.Text = UiText.Get(lang, "retention");
        _retentionHint.Text = UiText.Get(lang, "retentionHint");
        _backupDescription.Text = UiText.Get(lang, "backupDescription");
        _exportButton.Text = UiText.Get(lang, "exportBackup");
        _restoreButton.Text = UiText.Get(lang, "restoreBackup");
        _resetButton.Text = UiText.Get(lang, "reset");
        _saveButton.Text = UiText.Get(lang, "save");
        _cancelButton.Text = UiText.Get(lang, "cancel");

        if (_retentionCombo.Items.Count == 6)
        {
            string[] keys = ["never", "day1", "days7", "days30", "days90", "days365"];
            for (int i = 0; i < keys.Length; i++)
                ((RetentionChoice)_retentionCombo.Items[i]!).UpdateLabel(UiText.Get(lang, keys[i]));
            _retentionCombo.Refresh();
        }

        if (_languageCombo.Items.Count > 0)
        {
            ((LanguageChoice)_languageCombo.Items[0]!).UpdateLabel("English");
            ((LanguageChoice)_languageCombo.Items[1]!).UpdateLabel("Русский");
            _languageCombo.Refresh();
        }
        if (_themeCombo.Items.Count == 3)
        {
            ((ThemeChoice)_themeCombo.Items[0]!).UpdateLabel(UiText.Get(lang, "themeLight"));
            ((ThemeChoice)_themeCombo.Items[1]!).UpdateLabel(UiText.Get(lang, "themeDark"));
            ((ThemeChoice)_themeCombo.Items[2]!).UpdateLabel(UiText.Get(lang, "themeSystem"));
            _themeCombo.Refresh();
        }
    }

    private void ApplyThemePreview()
    {
        ThemePalette palette = ThemeManager.Resolve(_working.Theme);
        ThemeManager.ApplyControlTree(this, palette);
        _hintLabel.ForeColor = palette.Muted;
        _appNameHint.ForeColor = palette.Muted;
        _exclusionExplanation.ForeColor = palette.Muted;
        _retentionHint.ForeColor = palette.Muted;
        _backupDescription.ForeColor = palette.Muted;
    }

    private void BeginCapture(string action)
    {
        _capturingAction = action;
        _tabs.SelectedTab = _shortcutsPage;
        UpdateHotkeyButtons();
        Focus();
    }

    private void HandleCaptureKeyDown(object? sender, KeyEventArgs e)
    {
        if (_capturingAction is null) return;

        if (e.KeyCode == Keys.Escape)
        {
            _capturingAction = null;
            UpdateHotkeyButtons();
            e.Handled = true;
            e.SuppressKeyPress = true;
            return;
        }

        if (e.KeyCode is Keys.ControlKey or Keys.Menu or Keys.ShiftKey or Keys.LWin or Keys.RWin)
        {
            e.Handled = true;
            e.SuppressKeyPress = true;
            return;
        }

        uint modifiers = 0;
        if (e.Control) modifiers |= NativeMethods.ModControl;
        if (e.Alt) modifiers |= NativeMethods.ModAlt;
        if (e.Shift) modifiers |= NativeMethods.ModShift;

        if (modifiers == 0)
        {
            MessageBox.Show(this, UiText.Get(_working.Language, "invalidHotkey"),
                UiText.Get(_working.Language, "settingsTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            e.Handled = true;
            e.SuppressKeyPress = true;
            return;
        }

        var binding = new HotkeyBinding { Modifiers = modifiers, VirtualKey = (uint)e.KeyCode };
        switch (_capturingAction)
        {
            case "Previous": _working.Previous = binding; break;
            case "Next": _working.Next = binding; break;
            case "ShowWindow": _working.ShowWindow = binding; break;
            case "PrivateMode": _working.PrivateMode = binding; break;
            case "QuickPicker": _working.QuickPicker = binding; break;
        }

        _capturingAction = null;
        UpdateHotkeyButtons();
        e.Handled = true;
        e.SuppressKeyPress = true;
    }

    private void UpdateHotkeyButtons()
    {
        string prompt = UiText.Get(_working.Language, "capturePrompt");
        _previousButton.Text = _capturingAction == "Previous" ? prompt : _working.Previous.ToDisplayString(_working.Language);
        _nextButton.Text = _capturingAction == "Next" ? prompt : _working.Next.ToDisplayString(_working.Language);
        _showButton.Text = _capturingAction == "ShowWindow" ? prompt : _working.ShowWindow.ToDisplayString(_working.Language);
        _privateModeButton.Text = _capturingAction == "PrivateMode" ? prompt : _working.PrivateMode.ToDisplayString(_working.Language);
        _quickPickerButton.Text = _capturingAction == "QuickPicker" ? prompt : _working.QuickPicker.ToDisplayString(_working.Language);
    }

    private void AddExcludedApp()
    {
        string value = _appNameBox.Text.Trim();
        if (value.Length == 0) return;
        string normalized = Path.GetFileNameWithoutExtension(value);
        if (string.IsNullOrWhiteSpace(normalized)) return;

        bool exists = _excludedAppsList.Items.Cast<string>().Any(item =>
            string.Equals(item, normalized, StringComparison.OrdinalIgnoreCase));
        if (!exists)
            _excludedAppsList.Items.Add(normalized);

        _appNameBox.Clear();
        SyncExcludedApps();
    }

    private void SyncExcludedApps()
    {
        _working.ExcludedApps = _excludedAppsList.Items.Cast<string>()
            .Select(value => value.Trim())
            .Where(value => value.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(value => value, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private void UpdateExclusionControls()
    {
        bool enabled = _exclusionsEnabled.Checked;
        _appNameBox.Enabled = enabled;
        _excludedAppsList.Enabled = enabled;
        _addAppButton.Enabled = enabled;
        _removeAppButton.Enabled = enabled;
    }

    public void LoadRestoredSettings(AppSettings settings)
    {
        _working.Language = settings.Language;
        _working.Theme = settings.Theme;
        _working.Previous = settings.Previous.Clone();
        _working.Next = settings.Next.Clone();
        _working.ShowWindow = settings.ShowWindow.Clone();
        _working.PrivateMode = settings.PrivateMode.Clone();
        _working.QuickPicker = settings.QuickPicker.Clone();
        _working.QuickPickerEnabled = settings.QuickPickerEnabled;
        _working.ExclusionsEnabled = settings.ExclusionsEnabled;
        _working.ExcludedApps = settings.ExcludedApps?.ToList() ?? [];
        _working.RetentionDays = settings.RetentionDays;
        ApplyLanguage();
        LoadWorkingValues();
        UpdateHotkeyButtons();
        ApplyThemePreview();
    }

    private void SaveAndClose()
    {
        SyncExcludedApps();
        HotkeyBinding[] bindings = [_working.Previous, _working.Next, _working.ShowWindow, _working.PrivateMode, _working.QuickPicker];
        for (int i = 0; i < bindings.Length; i++)
        {
            for (int j = i + 1; j < bindings.Length; j++)
            {
                if (bindings[i].SameAs(bindings[j]))
                {
                    MessageBox.Show(this, UiText.Get(_working.Language, "duplicateHotkeys"),
                        UiText.Get(_working.Language, "settingsTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }
        }

        ResultSettings = _working.Clone();
        DialogResult = DialogResult.OK;
        Close();
    }

    private sealed class LanguageChoice
    {
        public string Code { get; }
        private string _label;
        public LanguageChoice(string code, string label) { Code = code; _label = label; }
        public void UpdateLabel(string label) => _label = label;
        public override string ToString() => _label;
    }

    private sealed class ThemeChoice
    {
        public string Code { get; }
        private string _label;
        public ThemeChoice(string code, string label) { Code = code; _label = label; }
        public void UpdateLabel(string label) => _label = label;
        public override string ToString() => _label;
    }

    private sealed class RetentionChoice
    {
        public int Days { get; }
        private string _label;
        public RetentionChoice(int days, string label) { Days = days; _label = label; }
        public void UpdateLabel(string label) => _label = label;
        public override string ToString() => _label;
    }
}
