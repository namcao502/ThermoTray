namespace TempOverlay;

public class SettingsForm : Form
{
    private readonly Font _fSection = AppFonts.UiText(9f, FontStyle.Bold);
    private readonly Font _fBody = AppFonts.UiText(9.5f);
    private readonly Font _fStatus = AppFonts.UiText(8f);

    private readonly AppSettings _settings;
    private Color _cpuColor;
    private Color _gpuColor;
    private Color _warningColor;
    private Color _dangerColor;
    private int _warningTemperatureC;
    private int _dangerTemperatureC;

    private Panel _cpuSwatch = null!;
    private Panel _gpuSwatch = null!;
    private Panel _warningSwatch = null!;
    private Panel _dangerSwatch = null!;
    private TemperatureInput _warningTempInput = null!;
    private TemperatureInput _dangerTempInput = null!;
    private StyledDropDown _trayIconModeInput = null!;
    private CheckBox _startupCheck = null!;
    private Label _startupStatus = null!;
    private PictureBox _cpuPreview = null!;
    private PictureBox _gpuPreview = null!;
    private PictureBox _warningPreview = null!;
    private PictureBox _dangerPreview = null!;

    private readonly Panel _settingsPanel;

    public SettingsForm(AppSettings settings)
    {
        _settings = settings;
        _cpuColor = settings.GetCpuColor();
        _gpuColor = settings.GetGpuColor();
        _warningColor = settings.GetWarningColor();
        _dangerColor = settings.GetDangerColor();
        _warningTemperatureC = settings.GetWarningTemperatureC();
        _dangerTemperatureC = settings.GetDangerTemperatureC();

        AutoScaleMode = AutoScaleMode.Dpi;
        Font = _fBody;
        Text = "TempOverlay";
        Icon = AppIcon.Create();
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(440, 656);
        BackColor = SettingsLayout.Background;
        DoubleBuffered = true;

        _settingsPanel = new Panel { Bounds = new Rectangle(0, 0, 440, 656), BackColor = SettingsLayout.Background };
        BuildSettings();

        if (!_settings.StartWithWindows.HasValue)
        {
            _settings.StartWithWindows = _startupCheck.Checked;
            _settings.Save();
        }

        Controls.Add(_settingsPanel);
    }

    private void BuildSettings()
    {
        int y = 24;

        AddSectionHeader("Tray colors", y);
        y += 34;

        AddTrayIconModeRow(y);
        y += 46;
        AddColorRow("CPU color", _cpuColor, y, color => _cpuColor = color, out _cpuSwatch, out _cpuPreview);
        y += 46;
        AddColorRow("GPU color", _gpuColor, y, color => _gpuColor = color, out _gpuSwatch, out _gpuPreview);
        y += 46;
        AddColorRow("Warning color", _warningColor, y, color => _warningColor = color, out _warningSwatch, out _warningPreview);
        y += 46;
        AddColorRow("Danger color", _dangerColor, y, color => _dangerColor = color, out _dangerSwatch, out _dangerPreview);
        y += 52;

        _settingsPanel.Controls.Add(SettingsLayout.MakeDivider(y));
        y += 24;

        AddSectionHeader("Temperature", y);
        y += 34;

        AddTemperatureRow("Warning temp", "WarningTemperatureInput", _warningTemperatureC, y, 0, 149, out _warningTempInput);
        y += 46;
        AddTemperatureRow("Danger temp", "DangerTemperatureInput", _dangerTemperatureC, y, _warningTemperatureC + 1, 150, out _dangerTempInput);
        y += 52;

        var warningTempRef = _warningTempInput;
        var dangerTempRef = _dangerTempInput;
        warningTempRef.ValueChanged += (_, _) =>
        {
            var minDanger = Math.Min(warningTempRef.Value + 1, dangerTempRef.Maximum);
            dangerTempRef.Minimum = minDanger;
            if (dangerTempRef.Value < minDanger)
                dangerTempRef.Value = minDanger;
        };

        _settingsPanel.Controls.Add(SettingsLayout.MakeDivider(y));
        y += 24;

        AddSectionHeader("Startup", y);
        y += 34;

        _startupCheck = new CheckBox
        {
            Text = "Start with Windows",
            Bounds = new Rectangle(24, y, 240, 28),
            AutoSize = false,
            ForeColor = SettingsLayout.Text,
            BackColor = SettingsLayout.Background,
            Font = _fBody,
            Checked = _settings.StartWithWindows ?? StartupService.IsEnabled(),
            UseVisualStyleBackColor = false,
        };
        _settingsPanel.Controls.Add(_startupCheck);

        _startupStatus = SettingsLayout.MakeLabel(
            "",
            _fStatus,
            SettingsLayout.Error,
            new Rectangle(24, y + 30, 392, 16));
        _startupStatus.Visible = false;
        _settingsPanel.Controls.Add(_startupStatus);

        var resetColorsBtn = SettingsLayout.MakeButton("Reset colors", _fBody, new Rectangle(24, 552, 122, 32));
        resetColorsBtn.Click += (_, _) => ResetColors();
        var resetTempsBtn = SettingsLayout.MakeButton("Reset temps", _fBody, new Rectangle(159, 552, 122, 32));
        resetTempsBtn.Click += (_, _) => ResetTemperatures();
        var resetAllBtn = SettingsLayout.MakeButton("Reset all", _fBody, new Rectangle(294, 552, 122, 32));
        resetAllBtn.Click += (_, _) => ResetAll();
        _settingsPanel.Controls.AddRange([resetColorsBtn, resetTempsBtn, resetAllBtn]);

        var saveBtn = SettingsLayout.MakePrimaryButton("Save", _fBody, new Rectangle(24, 596, 392, 40));
        saveBtn.Click += Save;
        _settingsPanel.Controls.Add(saveBtn);
    }

    private void AddSectionHeader(string text, int y)
    {
        var label = SettingsLayout.MakeLabel(text, _fSection, SettingsLayout.Text, new Rectangle(24, y, 240, 22));
        _settingsPanel.Controls.Add(label);
    }

    private void AddTrayIconModeRow(int y)
    {
        _settingsPanel.Controls.Add(SettingsLayout.MakeLabel("Icon display", _fBody, SettingsLayout.Muted, new Rectangle(24, y + 5, 136, 24)));

        _trayIconModeInput = new StyledDropDown
        {
            Name = "TrayIconModeInput",
            Bounds = new Rectangle(172, y, 184, 32),
            Font = _fBody,
        };
        foreach (var mode in TrayIconModes.All)
            _trayIconModeInput.AddItem(TrayIconModes.ToDisplayName(mode));

        _trayIconModeInput.SelectedItem = TrayIconModes.ToDisplayName(_settings.GetTrayIconMode());
        _settingsPanel.Controls.Add(_trayIconModeInput);
    }

    private void AddColorRow(
        string label,
        Color initialColor,
        int y,
        Action<Color> onChanged,
        out Panel swatch,
        out PictureBox preview)
    {
        _settingsPanel.Controls.Add(SettingsLayout.MakeLabel(label, _fBody, SettingsLayout.Muted, new Rectangle(24, y + 5, 136, 24)));

        swatch = SettingsLayout.MakeSwatch(initialColor, new Rectangle(172, y, 82, 32));
        var swatchRef = swatch;

        var pick = SettingsLayout.MakeButton("Pick", _fBody, new Rectangle(266, y, 70, 32));
        preview = new PictureBox
        {
            Location = new Point(364, y),
            Size = new Size(32, 32),
            SizeMode = PictureBoxSizeMode.Normal,
            BackColor = Color.Transparent,
        };
        RefreshPreview(preview, initialColor);
        var previewRef = preview;

        pick.Click += (_, _) =>
        {
            var picked = PickColor(swatchRef.BackColor);
            if (!picked.HasValue) return;

            swatchRef.BackColor = picked.Value;
            onChanged(picked.Value);
            RefreshPreview(previewRef, picked.Value);
        };

        _settingsPanel.Controls.AddRange([swatch, pick, preview]);
    }

    private void AddTemperatureRow(string label, string name, int value, int y, int min, int max, out TemperatureInput input)
    {
        _settingsPanel.Controls.Add(SettingsLayout.MakeLabel(label, _fBody, SettingsLayout.Muted, new Rectangle(24, y + 6, 136, 24)));
        input = new TemperatureInput
        {
            Name = name,
            Bounds = new Rectangle(172, y, 184, 34),
            Minimum = min,
            Maximum = max,
            Value = Math.Clamp(value, min, max),
        };
        _settingsPanel.Controls.Add(input);
    }

    private static void RefreshPreview(PictureBox box, Color color)
    {
        var old = box.Image;
        using var icon = TrayApp.DrawIcon("75", color);
        box.Image = icon.ToBitmap();
        old?.Dispose();
    }

    private static Color? PickColor(Color current)
    {
        using var dlg = new ColorDialog { Color = current, FullOpen = true };
        return dlg.ShowDialog() == DialogResult.OK ? dlg.Color : null;
    }

    private void Save(object? sender, EventArgs e)
    {
        _startupStatus.Visible = false;
        _startupStatus.Text = "";

        var startupResult = StartupService.TrySet(_startupCheck.Checked);
        if (!startupResult.Success)
        {
            _startupCheck.Checked = _settings.StartWithWindows ?? StartupService.IsEnabled();
            _startupStatus.Text = startupResult.ErrorMessage;
            _startupStatus.Visible = true;
            return;
        }

        _settings.CpuColor = ColorTranslator.ToHtml(_cpuColor);
        _settings.GpuColor = ColorTranslator.ToHtml(_gpuColor);
        _settings.WarningColor = ColorTranslator.ToHtml(_warningColor);
        _settings.DangerColor = ColorTranslator.ToHtml(_dangerColor);
        _warningTempInput.CommitText();
        _dangerTempInput.CommitText();
        _settings.WarningTemperatureC = _warningTempInput.Value;
        _settings.DangerTemperatureC = _dangerTempInput.Value;
        _settings.TrayIconMode = TrayIconModes.FromDisplayName(_trayIconModeInput.SelectedItem);
        _settings.StartWithWindows = _startupCheck.Checked;
        _settings.Save();
        AppLogger.Info($"Start with Windows set to {_startupCheck.Checked}.");
        Close();
    }

    private void ResetColors()
    {
        _cpuColor = ColorTranslator.FromHtml(AppSettings.DefaultCpuColor);
        _gpuColor = ColorTranslator.FromHtml(AppSettings.DefaultGpuColor);
        _warningColor = ColorTranslator.FromHtml(AppSettings.DefaultWarningColor);
        _dangerColor = ColorTranslator.FromHtml(AppSettings.DefaultDangerColor);

        ApplySwatch(_cpuSwatch, _cpuPreview, _cpuColor);
        ApplySwatch(_gpuSwatch, _gpuPreview, _gpuColor);
        ApplySwatch(_warningSwatch, _warningPreview, _warningColor);
        ApplySwatch(_dangerSwatch, _dangerPreview, _dangerColor);
    }

    private void ResetTemperatures()
    {
        _warningTempInput.Value = AppSettings.DefaultWarningTemperatureC;
        _dangerTempInput.Minimum = AppSettings.DefaultWarningTemperatureC + 1;
        _dangerTempInput.Value = AppSettings.DefaultDangerTemperatureC;
    }

    private void ResetAll()
    {
        ResetColors();
        ResetTemperatures();
        _trayIconModeInput.SelectedItem = TrayIconModes.ToDisplayName(TrayIconModes.CpuAndGpu);
        _startupCheck.Checked = false;
    }

    private static void ApplySwatch(Panel swatch, PictureBox preview, Color color)
    {
        swatch.BackColor = color;
        RefreshPreview(preview, color);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _fSection.Dispose();
            _fBody.Dispose();
            _fStatus.Dispose();
            _cpuPreview?.Image?.Dispose();
            _gpuPreview?.Image?.Dispose();
            _warningPreview?.Image?.Dispose();
            _dangerPreview?.Image?.Dispose();
        }

        base.Dispose(disposing);
    }
}
