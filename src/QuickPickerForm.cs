using System.Drawing;
using System.Windows.Forms;

namespace ClipCycle;

public sealed class QuickPickerForm : Form
{
    private readonly TextBox _search = new();
    private readonly ListBox _items = new();
    private readonly Button _copyButton = new();
    private readonly Label _hint = new();
    private readonly List<ClipboardEntry> _entries;
    private readonly string _language;
    private readonly Action<ClipboardEntry> _copyEntry;
    private readonly List<ClipboardEntry> _visible = [];

    public QuickPickerForm(
        IEnumerable<ClipboardEntry> entries,
        string language,
        string theme,
        Action<ClipboardEntry> copyEntry)
    {
        _entries = entries
            .OrderByDescending(entry => entry.IsPinned)
            .ThenByDescending(entry => entry.CapturedAt)
            .ToList();
        _language = language;
        _copyEntry = copyEntry;

        Text = UiText.Get(language, "quickPickerTitle");
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        KeyPreview = true;
        ClientSize = new Size(440, 320);
        MinimumSize = new Size(300, 220);
        Font = new Font("Segoe UI", 9F);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(10),
            ColumnCount = 1,
            RowCount = 4
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _search.Dock = DockStyle.Fill;
        _search.PlaceholderText = UiText.Get(language, "quickPickerSearch");
        _search.TextChanged += (_, _) => RefreshItems();
        layout.Controls.Add(_search, 0, 0);

        _items.Dock = DockStyle.Fill;
        _items.IntegralHeight = false;
        _items.Font = new Font("Segoe UI", 9.5f);
        _items.FormattingEnabled = true;
        _items.Format += (_, e) =>
        {
            if (e.ListItem is ClipboardEntry entry)
                e.Value = entry.ToDisplayString(_language);
        };
        _items.DoubleClick += (_, _) => CopySelected();
        layout.Controls.Add(_items, 0, 1);

        _copyButton.Text = UiText.Get(language, "quickPickerCopy");
        _copyButton.Dock = DockStyle.Right;
        _copyButton.AutoSize = true;
        _copyButton.Click += (_, _) => CopySelected();
        layout.Controls.Add(_copyButton, 0, 2);

        _hint.AutoSize = true;
        _hint.Text = UiText.Get(language, "quickPickerHint");
        _hint.Margin = new Padding(0, 5, 0, 0);
        layout.Controls.Add(_hint, 0, 3);

        Controls.Add(layout);
        ThemeManager.ApplyControlTree(this, ThemeManager.Resolve(theme));
        Shown += (_, _) =>
        {
            // Keep the picker compact, but always fit the complete window inside the
            // monitor's usable area (including taskbar/work-area and DPI-scaled bounds).
            Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
            int availableWidth = Math.Max(1, area.Width - 24);
            int availableHeight = Math.Max(1, area.Height - 24);
            if (Width > availableWidth) Width = availableWidth;
            if (Height > availableHeight) Height = availableHeight;

            int x = Cursor.Position.X - Width / 2;
            int y = Cursor.Position.Y - Height / 2;
            x = Math.Clamp(x, area.Left + 12, Math.Max(area.Left + 12, area.Right - Width - 12));
            y = Math.Clamp(y, area.Top + 12, Math.Max(area.Top + 12, area.Bottom - Height - 12));
            Bounds = new Rectangle(x, y, Width, Height);

            _search.Focus();
            RefreshItems();
        };
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                Close();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Enter)
            {
                CopySelected();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode is Keys.Down or Keys.Up)
            {
                if (_items.Items.Count > 0)
                {
                    int current = Math.Max(0, _items.SelectedIndex);
                    int delta = e.KeyCode == Keys.Down ? 1 : -1;
                    _items.SelectedIndex = Math.Clamp(current + delta, 0, _items.Items.Count - 1);
                    _items.Focus();
                }
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        };
    }

    private void RefreshItems()
    {
        string[] terms = _search.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        _visible.Clear();
        _visible.AddRange(_entries.Where(entry => Matches(entry, terms)));

        _items.BeginUpdate();
        _items.Items.Clear();
        foreach (ClipboardEntry entry in _visible)
            _items.Items.Add(entry);
        _items.EndUpdate();
        if (_items.Items.Count > 0)
            _items.SelectedIndex = 0;
        _copyButton.Enabled = _items.Items.Count > 0;
    }

    private static bool Matches(ClipboardEntry entry, IReadOnlyList<string> terms)
    {
        if (terms.Count == 0) return true;
        string content = entry.Kind + " " + entry.Text + " " + string.Join(" ", entry.Files) + " " + entry.SourceApp;
        return terms.All(term => content.Contains(term, StringComparison.OrdinalIgnoreCase));
    }

    private void CopySelected()
    {
        if (_items.SelectedItem is ClipboardEntry entry)
        {
            _copyEntry(entry);
            Close();
        }
    }
}
