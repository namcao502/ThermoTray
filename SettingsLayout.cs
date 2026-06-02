namespace TempOverlay;

internal static class SettingsLayout
{
    internal static readonly Color Background = Color.FromArgb(18, 18, 18);
    internal static readonly Color Border = Color.FromArgb(50, 50, 50);
    internal static readonly Color Accent = Color.FromArgb(0, 120, 255);
    internal static readonly Color AccentHover = Color.FromArgb(0, 100, 220);
    internal static readonly Color Text = Color.FromArgb(232, 232, 232);
    internal static readonly Color Muted = Color.FromArgb(155, 155, 155);
    internal static readonly Color Input = Color.FromArgb(40, 40, 40);
    internal static readonly Color InputHover = Color.FromArgb(55, 55, 55);
    internal static readonly Color Error = Color.FromArgb(255, 90, 90);

    internal static Label MakeLabel(string text, Font font, Color color, Rectangle bounds) =>
        new()
        {
            Text = text,
            Font = font,
            ForeColor = color,
            BackColor = Color.Transparent,
            Bounds = bounds,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoSize = false,
            UseCompatibleTextRendering = false,
        };

    internal static Button MakeButton(string text, Font font, Rectangle bounds)
    {
        var button = new Button
        {
            Text = text,
            Bounds = bounds,
            FlatStyle = FlatStyle.Flat,
            Font = font,
            ForeColor = Text,
            BackColor = Input,
            Cursor = Cursors.Hand,
            TextAlign = ContentAlignment.MiddleCenter,
            UseCompatibleTextRendering = false,
        };
        button.FlatAppearance.BorderColor = Border;
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.MouseOverBackColor = InputHover;
        return button;
    }

    internal static Button MakePrimaryButton(string text, Font font, Rectangle bounds)
    {
        var button = MakeButton(text, font, bounds);
        button.BackColor = Accent;
        button.ForeColor = Color.White;
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = AccentHover;
        return button;
    }

    internal static Panel MakeSwatch(Color color, Rectangle bounds)
    {
        var swatch = new Panel
        {
            Bounds = bounds,
            BackColor = color,
            Cursor = Cursors.Hand,
        };

        swatch.Paint += (_, e) =>
        {
            using var pen = new Pen(Border);
            e.Graphics.DrawRectangle(pen, 0, 0, swatch.Width - 1, swatch.Height - 1);
        };

        return swatch;
    }

    internal static Panel MakeDivider(int y) =>
        new()
        {
            Location = new Point(24, y),
            Size = new Size(392, 1),
            BackColor = Border,
        };
}
