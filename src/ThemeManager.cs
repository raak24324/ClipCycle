using Microsoft.Win32;
using System.Drawing;
using System.Windows.Forms;

namespace ClipCycle;

public sealed record ThemePalette(
    Color Window,
    Color Surface,
    Color Input,
    Color Text,
    Color Muted,
    Color Border,
    Color Button,
    Color ButtonHover,
    Color ButtonPressed,
    Color Selection,
    Color NotesBackground,
    Color NotesTitle,
    Color NotesText,
    Color StatusBackground,
    Color StatusText,
    bool IsDark);

public static class ThemeManager
{
    private static readonly ThemePalette Light = new(
        Color.FromArgb(245, 247, 250),
        Color.FromArgb(255, 255, 255),
        Color.FromArgb(255, 255, 255),
        Color.FromArgb(32, 37, 45),
        Color.FromArgb(103, 113, 127),
        Color.FromArgb(211, 218, 228),
        Color.FromArgb(235, 239, 245),
        Color.FromArgb(222, 230, 240),
        Color.FromArgb(207, 220, 237),
        Color.FromArgb(216, 232, 252),
        Color.FromArgb(255, 247, 205),
        Color.FromArgb(92, 75, 35),
        Color.FromArgb(74, 63, 39),
        Color.FromArgb(239, 242, 246),
        Color.FromArgb(78, 87, 100),
        false);

    private static readonly ThemePalette Dark = new(
        Color.FromArgb(29, 31, 35),
        Color.FromArgb(37, 40, 45),
        Color.FromArgb(27, 29, 33),
        Color.FromArgb(235, 238, 243),
        Color.FromArgb(164, 172, 184),
        Color.FromArgb(62, 67, 76),
        Color.FromArgb(51, 56, 64),
        Color.FromArgb(65, 72, 83),
        Color.FromArgb(76, 86, 101),
        Color.FromArgb(55, 72, 95),
        Color.FromArgb(60, 53, 34),
        Color.FromArgb(238, 213, 143),
        Color.FromArgb(229, 216, 180),
        Color.FromArgb(34, 37, 42),
        Color.FromArgb(192, 199, 209),
        true);

    public static string Normalize(string? theme) => theme?.ToLowerInvariant() switch
    {
        "light" => "light",
        "dark" => "dark",
        _ => "system"
    };

    public static ThemePalette Resolve(string? theme) => Normalize(theme) switch
    {
        "light" => Light,
        "dark" => Dark,
        _ => IsWindowsDarkMode() ? Dark : Light
    };

    private static bool IsWindowsDarkMode()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            object? value = key?.GetValue("AppsUseLightTheme");
            return value is int lightMode && lightMode == 0;
        }
        catch
        {
            return false;
        }
    }

    public static void ApplyControlTree(Control root, ThemePalette palette)
    {
        if (root is GearButton gear)
        {
            gear.SetTheme(palette.Button, palette.ButtonHover, palette.ButtonPressed,
                palette.Border, palette.Text);
        }
        else if (root is Button button)
        {
            button.UseVisualStyleBackColor = false;
            button.FlatStyle = FlatStyle.Flat;
            button.BackColor = palette.Button;
            button.ForeColor = palette.Text;
            button.FlatAppearance.BorderColor = palette.Border;
            button.FlatAppearance.MouseOverBackColor = palette.ButtonHover;
            button.FlatAppearance.MouseDownBackColor = palette.ButtonPressed;
        }
        else if (root is TextBoxBase textBox)
        {
            textBox.BackColor = palette.Input;
            textBox.ForeColor = palette.Text;
        }
        else if (root is ListBox listBox)
        {
            listBox.BackColor = palette.Input;
            listBox.ForeColor = palette.Text;
        }
        else if (root is ComboBox comboBox)
        {
            comboBox.BackColor = palette.Input;
            comboBox.ForeColor = palette.Text;
        }
        else if (root is Label label)
        {
            label.BackColor = Color.Transparent;
            label.ForeColor = palette.Text;
        }
        else if (root is SplitContainer split)
        {
            split.BackColor = palette.Border;
            split.Panel1.BackColor = palette.Surface;
            split.Panel2.BackColor = palette.Surface;
        }
        else if (root is TableLayoutPanel or FlowLayoutPanel)
        {
            if (root.BackColor != Color.Transparent)
                root.BackColor = palette.Window;
            root.ForeColor = palette.Text;
        }
        else if (root is Panel)
        {
            root.BackColor = palette.Surface;
            root.ForeColor = palette.Text;
        }
        else if (root is Form)
        {
            root.BackColor = palette.Window;
            root.ForeColor = palette.Text;
        }
        else
        {
            root.BackColor = palette.Window;
            root.ForeColor = palette.Text;
        }

        foreach (Control child in root.Controls)
            ApplyControlTree(child, palette);
    }

    public static void ApplyToolStrip(ToolStrip strip, ThemePalette palette)
    {
        strip.BackColor = palette.StatusBackground;
        strip.ForeColor = palette.StatusText;
        strip.RenderMode = ToolStripRenderMode.System;
        foreach (ToolStripItem item in strip.Items)
        {
            item.BackColor = palette.StatusBackground;
            item.ForeColor = palette.StatusText;
        }
    }
}
