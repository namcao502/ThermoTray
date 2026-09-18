using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using LibreHardwareMonitor.Hardware;

namespace TrayTemps;

public class TrayApp : ApplicationContext
{
    private readonly NotifyIcon _cpuIcon;
    private readonly NotifyIcon _gpuIcon;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly Computer _computer;
    private readonly SemaphoreSlim _sensorLock = new(1, 1);
    private AppSettings _settings;
    private SettingsForm? _settingsForm;
    private string _lastCpuStr = "";
    private string _lastGpuStr = "";
    private Color _lastCpuRenderColor = Color.Empty;
    private Color _lastGpuRenderColor = Color.Empty;
    private string _lastTooltip = "";
    private int _readInFlight;
    private bool _disposed;

    public TrayApp(Computer computer)
    {
        _settings = AppSettings.Load();
        _computer = computer;

        var menu = new ContextMenuStrip();
        menu.Items.Add("Settings", null, (_, _) => OpenSettings());
        menu.Items.Add("Diagnostics", null, (_, _) => OpenDiagnostics());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitApp());

        _cpuIcon = new NotifyIcon { ContextMenuStrip = menu, Visible = true };
        _gpuIcon = new NotifyIcon { ContextMenuStrip = menu, Visible = true };

        _cpuIcon.DoubleClick += (_, _) => OpenSettings();
        _gpuIcon.DoubleClick += (_, _) => OpenSettings();

        _timer = new System.Windows.Forms.Timer { Interval = 1000 };
        _timer.Tick += async (_, _) => await OnTickAsync();
        _timer.Start();

        try
        {
            ApplyReadings(HardwareTemperatureReader.Read(_computer));
        }
        catch (Exception ex)
        {
            AppLogger.Error($"Initial sensor read failed: {ex.Message}");
        }
    }

    private void OpenSettings()
    {
        if (_settingsForm != null)
        {
            _settingsForm.WindowState = FormWindowState.Normal;
            _settingsForm.Activate();
            return;
        }

        _settingsForm = new SettingsForm(_settings);
        _settingsForm.FormClosed += (_, _) =>
        {
            _settings = AppSettings.Load();
            ResetIconCache();
            _settingsForm = null;
        };
        _settingsForm.Show();
    }

    private async void OpenDiagnostics()
    {
        var snapshot = await CaptureDiagnosticsSnapshotAsync();
        if (_disposed || snapshot == null) return;
        using var form = new DiagnosticsForm(snapshot, CaptureDiagnosticsSnapshotAsync);
        form.ShowDialog();
    }

    private async Task<DiagnosticsSnapshot?> CaptureDiagnosticsSnapshotAsync()
    {
        if (_disposed) return null;

        await _sensorLock.WaitAsync();
        try
        {
            return await Task.Run(() => DiagnosticsService.Capture(_computer));
        }
        catch (Exception ex)
        {
            AppLogger.Error($"Diagnostics capture failed: {ex.Message}");
            return null;
        }
        finally
        {
            _sensorLock.Release();
        }
    }

    private async Task OnTickAsync()
    {
        if (Interlocked.CompareExchange(ref _readInFlight, 1, 0) != 0)
            return;

        try
        {
            HardwareTemperatureReadings? readings = null;
            await _sensorLock.WaitAsync();
            try
            {
                readings = await Task.Run(() => HardwareTemperatureReader.Read(_computer));
            }
            catch (Exception ex)
            {
                AppLogger.Error($"Sensor read failed: {ex.Message}");
            }
            finally
            {
                _sensorLock.Release();
            }

            if (readings != null && !_disposed)
                ApplyReadings(readings);
        }
        finally
        {
            Interlocked.Exchange(ref _readInFlight, 0);
        }
    }

    private void ApplyReadings(HardwareTemperatureReadings readings)
    {
        var presentation = TrayIconPresentation.Resolve(_settings, readings.Cpu, readings.Gpu);
        ApplyIconSlot(_cpuIcon, presentation.Primary, ref _lastCpuStr, ref _lastCpuRenderColor);
        ApplyIconSlot(_gpuIcon, presentation.Secondary, ref _lastGpuStr, ref _lastGpuRenderColor);
    }

    private void ApplyIconSlot(NotifyIcon icon, TrayIconSlot slot, ref string lastValue, ref Color lastColor)
    {
        icon.Visible = slot.Visible;
        if (!slot.Visible)
            return;

        if (slot.Tooltip != _lastTooltip)
        {
            _cpuIcon.Text = slot.Tooltip;
            _gpuIcon.Text = slot.Tooltip;
            _lastTooltip = slot.Tooltip;
        }

        if (slot.Value == lastValue && slot.Color == lastColor)
            return;

        icon.Icon?.Dispose();
        icon.Icon = DrawIcon(slot.Value, slot.Color);
        lastValue = slot.Value;
        lastColor = slot.Color;
    }

    private void ResetIconCache()
    {
        _lastCpuStr = "";
        _lastGpuStr = "";
        _lastCpuRenderColor = Color.Empty;
        _lastGpuRenderColor = Color.Empty;
        _lastTooltip = "";
    }

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);

    // Supersampled source canvas. Windows downscales the HICON we hand it to the
    // tray's DPI-dependent size (16px @100%, 24 @150%, 32 @200%, 48 @300%...), so a
    // 64px source stays sharp up to 400% DPI instead of being upscaled and blurred.
    // Padding is kept proportional (2/64 == old 1/32) so the rendered look is identical.
    private const int IconSize = 64;
    private const float IconPadding = 2f;
    private const float IconSourceFontSize = 48f;

    internal static Icon DrawIcon(string value, Color valueColor)
    {
        using var bmp = new Bitmap(IconSize, IconSize);
        using var g = Graphics.FromImage(bmp);

        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        using var font = AppFonts.Number(IconSourceFontSize, FontStyle.Bold, GraphicsUnit.Pixel);
        using var path = new GraphicsPath();
        using var sf = CreateIconStringFormat();
        using var brush = new SolidBrush(valueColor);

        path.AddString(value, font.FontFamily, (int)font.Style, IconSourceFontSize, PointF.Empty, sf);
        FitPathToIcon(path);
        g.FillPath(brush, path);

        var hIcon = bmp.GetHicon();
        try { return (Icon)Icon.FromHandle(hIcon).Clone(); }
        finally { DestroyIcon(hIcon); }
    }

    private static void FitPathToIcon(GraphicsPath path)
    {
        var bounds = path.GetBounds();
        if (bounds.Width <= 0f || bounds.Height <= 0f)
            return;

        float targetSize = IconSize - (IconPadding * 2f);
        // Scale X and Y independently so the digits fill the whole square icon for
        // maximum legibility at the tiny 16x16 tray size (user preference). This
        // distorts the glyph aspect ratio, which is an accepted trade-off here.
        float scaleX = targetSize / bounds.Width;
        float scaleY = targetSize / bounds.Height;

        using var matrix = new Matrix();
        matrix.Translate(-bounds.X, -bounds.Y, MatrixOrder.Append);
        matrix.Scale(scaleX, scaleY, MatrixOrder.Append);
        matrix.Translate(IconPadding, IconPadding, MatrixOrder.Append);
        path.Transform(matrix);
    }

    private static StringFormat CreateIconStringFormat() =>
        new(StringFormat.GenericTypographic)
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
        };

    private void ExitApp()
    {
        _disposed = true;
        _timer.Stop();
        _timer.Dispose();

        _sensorLock.Wait();
        try
        {
            _computer.Close();
        }
        finally
        {
            _sensorLock.Release();
        }

        _cpuIcon.Visible = false;
        _gpuIcon.Visible = false;
        _sensorLock.Dispose();
        Application.Exit();
    }
}
