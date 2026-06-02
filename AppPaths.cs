namespace TempOverlay;

internal static class AppPaths
{
    internal static string DataDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "TempOverlay");

    internal static string SettingsPath => Path.Combine(DataDirectory, "settings.json");

    internal static string LogPath => Path.Combine(DataDirectory, "logs", "app.log");
}
