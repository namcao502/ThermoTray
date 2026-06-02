namespace TempOverlay;

internal static class AppLogger
{
    internal static void Info(string message) => Write("INFO", message);

    internal static void Error(string message) => Write("ERROR", message);

    internal static void Write(string level, string message, string? logPath = null)
    {
        try
        {
            var path = logPath ?? AppPaths.LogPath;
            var dir = Path.GetDirectoryName(path)!;
            Directory.CreateDirectory(dir);
            File.AppendAllText(path, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{level}] {message}{Environment.NewLine}");
        }
        catch { }
    }
}
