namespace TrayTemps.Tests;

public class AppLoggerTests
{
    [Fact]
    public void Write_appends_timestamped_log_line()
    {
        var logPath = Path.Combine(Path.GetTempPath(), "TrayTempsTests", Guid.NewGuid().ToString("N"), "app.log");

        AppLogger.Write("INFO", "hello", logPath);

        var log = File.ReadAllText(logPath);
        Assert.Contains("[INFO]", log);
        Assert.Contains("hello", log);
    }
}
