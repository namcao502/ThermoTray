using System.Drawing.Text;

namespace TempOverlay;

internal static class AppFonts
{
    private static readonly string[] DisplayCandidates =
    [
        "SF Pro Display",
        "SF Pro",
        "Segoe UI Variable Display",
        "Segoe UI Variable",
        "Segoe UI",
        "Arial",
    ];

    private static readonly string[] TextCandidates =
    [
        "SF Pro Text",
        "SF Pro",
        "Segoe UI Variable Text",
        "Segoe UI Variable",
        "Segoe UI",
        "Arial",
    ];

    private static readonly string[] NumberCandidates =
    [
        "SF Pro Rounded",
        "SF Pro Display",
        "SF Pro",
        "Segoe UI Variable Display",
        "Segoe UI Variable",
        "Segoe UI",
        "Arial",
    ];

    private static readonly Lazy<HashSet<string>> InstalledFamilies = new(GetInstalledFamilies);

    public static Font Display(float size, FontStyle style = FontStyle.Regular) =>
        Create(DisplayCandidates, size, style, GraphicsUnit.Point);

    public static Font Text(float size, FontStyle style = FontStyle.Regular) =>
        Create(TextCandidates, size, style, GraphicsUnit.Point);

    public static Font Number(float size, FontStyle style, GraphicsUnit unit) =>
        Create(NumberCandidates, size, style, unit);

    private static Font Create(string[] candidates, float size, FontStyle style, GraphicsUnit unit)
    {
        foreach (var familyName in candidates)
        {
            if (!InstalledFamilies.Value.Contains(familyName)) continue;
            return new Font(familyName, size, style, unit);
        }

        return new Font(FontFamily.GenericSansSerif, size, style, unit);
    }

    private static HashSet<string> GetInstalledFamilies()
    {
        using var collection = new InstalledFontCollection();
        return collection.Families
            .Select(family => family.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }
}
