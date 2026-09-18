using System.Drawing.Drawing2D;

namespace TrayTemps;

// A rounded card surface for stacking labeled sections in a popup, instead of a
// TabControl (owner-drawn tabs were visually rough and click handling felt unstable).
internal sealed class DiagnosticsCard : Panel
{
    private const int Radius = 12;

    internal DiagnosticsCard()
    {
        SetStyle(
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.AllPaintingInWmPaint,
            true);
        BackColor = SettingsLayout.Background;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        var d = Radius * 2;
        using var path = new GraphicsPath();
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();

        using var brush = new SolidBrush(SettingsLayout.Input);
        g.FillPath(brush, path);

        using var pen = new Pen(SettingsLayout.Border);
        g.DrawPath(pen, path);
    }
}
