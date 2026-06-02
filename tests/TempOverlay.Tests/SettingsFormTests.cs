using System.Windows.Forms;

namespace TempOverlay.Tests;

public class SettingsFormTests
{
    [Fact]
    public void Settings_form_has_no_custom_top_title_header()
    {
        RunOnStaThread(() =>
        {
            using var form = new SettingsForm(CreateSettings());

            Assert.Equal(new Size(440, 656), form.ClientSize);
            Assert.DoesNotContain(FindControls<Label>(form), label => label.Text == "TempOverlay");
        });
    }

    [Fact]
    public void Settings_form_exposes_tray_icon_mode_picker()
    {
        RunOnStaThread(() =>
        {
            using var form = new SettingsForm(CreateSettings());

            var dropdown = FindControls<StyledDropDown>(form).Single();

            Assert.Equal("TrayIconModeInput", dropdown.Name);
            Assert.Contains("Hottest temperature", dropdown.Items);
            Assert.Empty(FindControls<ComboBox>(form));
        });
    }

    [Fact]
    public void Temperature_rows_use_custom_inputs_without_native_spinner()
    {
        RunOnStaThread(() =>
        {
            using var form = new SettingsForm(CreateSettings());

            var inputs = FindControls<TemperatureInput>(form).ToArray();

            Assert.Equal(2, inputs.Length);
            Assert.Empty(FindControls<NumericUpDown>(form));
            Assert.Contains(inputs, input => input.Name == "WarningTemperatureInput");
            Assert.Contains(inputs, input => input.Name == "DangerTemperatureInput");
        });
    }

    [Fact]
    public void Warning_temperature_change_keeps_danger_above_warning()
    {
        RunOnStaThread(() =>
        {
            using var form = new SettingsForm(CreateSettings());

            var warning = FindControls<TemperatureInput>(form).Single(input => input.Name == "WarningTemperatureInput");
            var danger = FindControls<TemperatureInput>(form).Single(input => input.Name == "DangerTemperatureInput");

            warning.Value = 100;

            Assert.Equal(101, danger.Minimum);
            Assert.Equal(101, danger.Value);
        });
    }

    [Fact]
    public void Reset_temps_button_restores_default_thresholds()
    {
        RunOnStaThread(() =>
        {
            var settings = CreateSettings();
            settings.WarningTemperatureC = 30;
            settings.DangerTemperatureC = 40;
            using var form = new SettingsForm(settings);
            form.Show();

            FindButton(form, "Reset temps")!.PerformClick();

            var warning = FindControls<TemperatureInput>(form).Single(input => input.Name == "WarningTemperatureInput");
            var danger = FindControls<TemperatureInput>(form).Single(input => input.Name == "DangerTemperatureInput");

            Assert.Equal(75, warning.Value);
            Assert.Equal(90, danger.Value);
        });
    }

    private static AppSettings CreateSettings() =>
        new()
        {
            StartWithWindows = false,
            WarningTemperatureC = 75,
            DangerTemperatureC = 90,
        };

    private static IEnumerable<T> FindControls<T>(Control root) where T : Control
    {
        foreach (Control control in root.Controls)
        {
            if (control is T match)
                yield return match;

            foreach (var childMatch in FindControls<T>(control))
                yield return childMatch;
        }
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

    private static void RunOnStaThread(Action action)
    {
        Exception? exception = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { exception = ex; }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (exception != null)
            throw exception;
    }
}
