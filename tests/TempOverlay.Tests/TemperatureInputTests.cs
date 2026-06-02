using System.Windows.Forms;

namespace TempOverlay.Tests;

public class TemperatureInputTests
{
    [Fact]
    public void Typing_partial_value_does_not_clamp_until_committed()
    {
        RunOnStaThread(() =>
        {
            using var input = new TemperatureInput
            {
                Minimum = 76,
                Maximum = 150,
                Value = 90,
            };

            var textBox = FindControls<TextBox>(input).Single();

            textBox.Text = "9";
            Assert.Equal(90, input.Value);

            textBox.Text = "95";
            input.CommitText();

            Assert.Equal(95, input.Value);
        });
    }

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
