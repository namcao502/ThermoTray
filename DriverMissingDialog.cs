namespace TempOverlay;

internal enum DriverMissingDialogResult
{
    Closed,
    Recheck,
}

internal static class DriverMissingDialog
{
    private static readonly Color CBg = Color.FromArgb(30, 30, 30);
    private static readonly Color CText = Color.White;
    private static readonly Color CMuted = Color.FromArgb(185, 185, 185);
    private static readonly Color CAccent = Color.FromArgb(0, 113, 197);
    private static readonly Color CSurface = Color.FromArgb(60, 60, 60);

    internal static DriverMissingDialogResult Show(
        Func<Task<PawnIoInstallResult>> installPawnIo,
        Action openFallbackPage)
    {
        var result = DriverMissingDialogResult.Closed;
        using var form = Create(
            installPawnIo,
            openFallbackPage,
            requestDriverRecheck: () =>
            {
                result = DriverMissingDialogResult.Recheck;
            });
        form.ShowDialog();
        return result;
    }

    internal static Form Create(
        Func<Task<PawnIoInstallResult>> installPawnIo,
        Action openFallbackPage,
        Action requestDriverRecheck)
    {
        var form = new Form
        {
            Text = "TempOverlay - Driver Required",
            Icon = AppIcon.Create(),
            FormBorderStyle = FormBorderStyle.FixedSingle,
            MaximizeBox = false,
            MinimizeBox = false,
            StartPosition = FormStartPosition.CenterScreen,
            ClientSize = new Size(400, 190),
            BackColor = CBg,
            AutoScaleMode = AutoScaleMode.Dpi,
            Font = AppFonts.UiText(9f),
        };

        var icon = new Label
        {
            Text = "!",
            Font = AppFonts.UiDisplay(24f, FontStyle.Bold),
            ForeColor = Color.FromArgb(255, 200, 0),
            Location = new Point(18, 22),
            AutoSize = true,
            UseCompatibleTextRendering = false,
        };

        var msg = new Label
        {
            Text = "PawnIO driver is not installed.\nInstall PawnIO to enable hardware\ntemperature reading.",
            ForeColor = CText,
            Font = AppFonts.UiText(9f),
            Bounds = new Rectangle(64, 20, 310, 70),
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            UseCompatibleTextRendering = false,
        };

        var installBtn = Button("Install PawnIO", new Rectangle(16, 144, 176, 30), CAccent);
        var closeBtn = Button("Close", new Rectangle(208, 144, 176, 30), CSurface);

        installBtn.Click += async (_, _) =>
        {
            installBtn.Enabled = false;
            installBtn.Text = "Installing...";
            msg.Text = "Downloading PawnIO installer.\nFollow the installer prompts when\nit opens.";

            var result = await installPawnIo();

            installBtn.Enabled = true;
            if (result.Success)
            {
                AppLogger.Info("PawnIO installer finished; requesting driver recheck.");
                requestDriverRecheck();
                form.Close();
                return;
            }

            msg.Text = $"Automatic install failed.\n{Shorten(result.Message)}";
            installBtn.Text = "Try Again";
            ShowFallbackButton(form, installBtn, closeBtn, openFallbackPage);
        };

        closeBtn.Click += (_, _) => form.Close();

        form.Controls.AddRange([icon, msg, installBtn, closeBtn]);
        return form;
    }

    private static Button Button(string text, Rectangle bounds, Color backColor)
    {
        var button = new Button
        {
            Text = text,
            Bounds = bounds,
            FlatStyle = FlatStyle.Flat,
            ForeColor = CText,
            BackColor = backColor,
            Cursor = Cursors.Hand,
            UseCompatibleTextRendering = false,
        };
        button.FlatAppearance.BorderSize = 0;
        return button;
    }

    private static void ShowFallbackButton(Form form, Button installBtn, Button closeBtn, Action openFallbackPage)
    {
        if (FindButton(form, "Open Website") != null)
            return;

        installBtn.Bounds = new Rectangle(16, 144, 112, 30);
        var fallbackBtn = Button("Open Website", new Rectangle(140, 144, 128, 30), CSurface);
        closeBtn.Bounds = new Rectangle(280, 144, 104, 30);
        fallbackBtn.Click += (_, _) => openFallbackPage();

        form.Controls.Add(fallbackBtn);
    }

    private static string Shorten(string message)
    {
        const int maxLength = 82;
        if (message.Length <= maxLength)
            return message;

        return message[..(maxLength - 3)] + "...";
    }

    private static Button? FindButton(Control root, string text)
    {
        foreach (Control control in root.Controls)
        {
            if (control is Button button && button.Text == text)
                return button;

            var match = FindButton(control, text);
            if (match != null)
                return match;
        }

        return null;
    }
}
