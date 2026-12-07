using System.Drawing.Drawing2D;

namespace ClipCycle;

/// <summary>A compact settings button with a vector-drawn, geometrically centered gear.</summary>
public sealed class GearButton : Button
{
    private bool _mouseOver;
    private bool _pressed;
    private Color _buttonBackColor = SystemColors.Control;
    private Color _buttonHoverColor = SystemColors.ControlLight;
    private Color _buttonPressedColor = SystemColors.ControlDark;
    private Color _buttonBorderColor = SystemColors.ControlDark;
    private Color _gearColor = SystemColors.ControlText;

    public GearButton()
    {
        Text = string.Empty;
        AccessibleName = "Settings";
        TabStop = true;
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
        UseVisualStyleBackColor = false;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
    }

    public void SetTheme(Color background, Color hover, Color pressed, Color border, Color gear)
    {
        _buttonBackColor = background;
        _buttonHoverColor = hover;
        _buttonPressedColor = pressed;
        _buttonBorderColor = border;
        _gearColor = gear;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Color fill = !Enabled ? _buttonBackColor : _pressed ? _buttonPressedColor : _mouseOver ? _buttonHoverColor : _buttonBackColor;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var background = new SolidBrush(fill))
        using (var border = new Pen(_buttonBorderColor))
        {
            Rectangle bounds = new(ClientRectangle.X, ClientRectangle.Y, Math.Max(0, ClientRectangle.Width - 1), Math.Max(0, ClientRectangle.Height - 1));
            e.Graphics.FillRectangle(background, bounds);
            e.Graphics.DrawRectangle(border, bounds);
        }

        DrawGear(e.Graphics);

        if (Focused)
        {
            Rectangle focusBounds = Rectangle.Inflate(ClientRectangle, -5, -5);
            ControlPaint.DrawFocusRectangle(e.Graphics, focusBounds, _gearColor, fill);
        }
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _mouseOver = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _mouseOver = false;
        _pressed = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            _pressed = true;
            Invalidate();
        }
        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        _pressed = false;
        Invalidate();
        base.OnMouseUp(e);
    }

    private void DrawGear(Graphics graphics)
    {
        Rectangle bounds = ClientRectangle;
        float centerX = bounds.Left + bounds.Width / 2f;
        float centerY = bounds.Top + bounds.Height / 2f;
        float scale = Math.Min(bounds.Width, bounds.Height);
        float rootRadius = scale * 0.255f;
        float tipRadius = scale * 0.365f;
        float halfToothAngle = MathF.PI / 8f * 0.36f;

        var points = new PointF[32];
        float[] offsets = [-halfToothAngle, -halfToothAngle * 0.55f, halfToothAngle * 0.55f, halfToothAngle];
        float[] radii = [rootRadius, tipRadius, tipRadius, rootRadius];

        for (int tooth = 0; tooth < 8; tooth++)
        {
            float toothCenter = -MathF.PI / 2f + tooth * (MathF.PI / 4f);
            for (int corner = 0; corner < 4; corner++)
            {
                float angle = toothCenter + offsets[corner];
                float radius = radii[corner];
                points[tooth * 4 + corner] = new PointF(
                    centerX + MathF.Cos(angle) * radius,
                    centerY + MathF.Sin(angle) * radius);
            }
        }

        using var gearPath = new GraphicsPath(FillMode.Alternate);
        gearPath.AddPolygon(points);
        float holeRadius = rootRadius * 0.48f;
        gearPath.AddEllipse(centerX - holeRadius, centerY - holeRadius, holeRadius * 2f, holeRadius * 2f);
        using var brush = new SolidBrush(Enabled ? _gearColor : SystemColors.GrayText);
        graphics.FillPath(brush, gearPath);
    }
}
