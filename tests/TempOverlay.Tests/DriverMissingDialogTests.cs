using System.Windows.Forms;

namespace TempOverlay.Tests;

public class DriverMissingDialogTests
{
    [Fact]
    public void Install_click_closes_dialog_for_driver_recheck_after_successful_install()
    {
        RunOnStaThread(() =>
        {
            var installClicked = false;
            var downloadClicked = false;
            var formCloseResult = DriverMissingDialogResult.Closed;
            using var form = DriverMissingDialog.Create(
                installPawnIo: () =>
                {
                    installClicked = true;
                    return Task.FromResult(PawnIoInstallResult.Succeeded(0));
                },
                openFallbackPage: () => downloadClicked = true,
                requestDriverRecheck: () => formCloseResult = DriverMissingDialogResult.Recheck);
            form.Show();

            Assert.NotNull(FindButton(form, "Install PawnIO"));
            Assert.NotNull(FindButton(form, "Close"));

            FindButton(form, "Install PawnIO")!.PerformClick();
            Application.DoEvents();

            Assert.True(installClicked);
            Assert.False(downloadClicked);
            Assert.Equal(DriverMissingDialogResult.Recheck, formCloseResult);
        });
    }

    [Fact]
    public void Install_failure_offers_website_fallback()
    {
        RunOnStaThread(() =>
        {
            var downloadClicked = false;

            using var form = DriverMissingDialog.Create(
                installPawnIo: () => Task.FromResult(PawnIoInstallResult.Failed("Checksum mismatch.")),
                openFallbackPage: () => downloadClicked = true,
                requestDriverRecheck: () => { });
            form.Show();

            FindButton(form, "Install PawnIO")!.PerformClick();
            Application.DoEvents();

            var fallbackButton = FindButton(form, "Open Website");
            Assert.NotNull(fallbackButton);

            fallbackButton!.PerformClick();

            Assert.True(downloadClicked);
        });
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
