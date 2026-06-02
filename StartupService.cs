using System.Diagnostics;

namespace TempOverlay;

internal sealed record StartupOperationResult(bool Success, string? ErrorMessage);

internal static class StartupService
{
    private const string TaskName = "TempOverlay";

    internal static bool IsEnabled()
    {
        try
        {
            using var process = Start("/query", "/tn", TaskName);
            if (process == null)
                return false;

            DrainOutput(process);
            process.WaitForExit();
            return process.ExitCode == 0;
        }
        catch (Exception ex)
        {
            AppLogger.Error($"StartupService.IsEnabled failed: {ex.Message}");
            return false;
        }
    }

    internal static StartupOperationResult TrySet(bool enable)
    {
        if (!enable && !IsEnabled())
            return new StartupOperationResult(true, null);

        try
        {
            using var process = enable ? StartCreate() : StartDelete();
            if (process == null)
                return Failure(enable, "Could not launch schtasks.");

            var (stdout, stderr) = DrainOutput(process);
            process.WaitForExit();

            if (process.ExitCode == 0)
            {
                AppLogger.Info(enable ? "Startup task registered." : "Startup task removed.");
                return new StartupOperationResult(true, null);
            }

            return Failure(enable, ExtractMessage(stderr, stdout, process.ExitCode));
        }
        catch (Exception ex)
        {
            return Failure(enable, ex.Message);
        }
    }

    private static Process? StartCreate()
    {
        var exePath = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule!.FileName;
        return Start(
            "/create",
            "/tn", TaskName,
            "/tr", $"\"{exePath}\"",
            "/sc", "onlogon",
            "/rl", "highest",
            "/f");
    }

    private static Process? StartDelete() =>
        Start("/delete", "/tn", TaskName, "/f");

    private static Process? Start(params string[] arguments)
    {
        var psi = new ProcessStartInfo("schtasks")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var arg in arguments)
            psi.ArgumentList.Add(arg);

        return Process.Start(psi);
    }

    private static (string Stdout, string Stderr) DrainOutput(Process process)
    {
        var stdout = process.StandardOutput.ReadToEnd();
        var stderr = process.StandardError.ReadToEnd();
        return (stdout, stderr);
    }

    private static StartupOperationResult Failure(bool enable, string message)
    {
        var verb = enable ? "register" : "remove";
        AppLogger.Error($"StartupService.TrySet({enable}) failed: {message}");
        return new StartupOperationResult(false, $"Could not {verb} startup task: {message}");
    }

    private static string ExtractMessage(string stderr, string stdout, int exitCode)
    {
        var raw =
            !string.IsNullOrWhiteSpace(stderr) ? stderr :
            !string.IsNullOrWhiteSpace(stdout) ? stdout :
            $"schtasks returned exit code {exitCode}.";

        var firstLine = raw
            .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .FirstOrDefault(line => line.Length > 0) ?? raw.Trim();

        return firstLine.Length > 200 ? firstLine[..197] + "..." : firstLine;
    }
}
