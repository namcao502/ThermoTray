using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;

namespace TempOverlay.Tests;

public class TrayIconRenderingTests
{
    [Theory]
    [InlineData("50")]
    [InlineData("60")]
    [InlineData("70")]
    [InlineData("88")]
    [InlineData("100")]
    public void DrawIcon_keeps_both_digits_large_and_visible_at_tray_size(string value)
    {
        using var icon = DrawIcon(value, Color.White);
        using var fullSize = icon.ToBitmap();
        using var traySize = Resize(fullSize, 16, 16);

        var bounds = GetBrightBounds(traySize);
        int leftInk = CountBrightPixels(traySize, 2, 0, 5, 16);
        int rightInk = CountBrightPixels(traySize, 9, 0, 5, 16);

        Assert.True(bounds.Width >= 13, $"{value} is too narrow at tray size: {bounds}.");
        Assert.True(bounds.Height >= 13, $"{value} is too short at tray size: {bounds}.");
        Assert.True(leftInk >= 2, $"{value} left digit is not visible enough.");
        Assert.True(rightInk >= 2, $"{value} right digit is not visible enough.");
    }

    private static Icon DrawIcon(string value, Color color)
    {
        var method = typeof(TrayApp).GetMethod("DrawIcon", BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new MissingMethodException(nameof(TrayApp), "DrawIcon");

        return (Icon)(method.Invoke(null, [value, color]) ?? throw new InvalidOperationException("DrawIcon returned null."));
    }

    private static Bitmap Resize(Bitmap source, int width, int height)
    {
        var target = new Bitmap(width, height);
        using var g = Graphics.FromImage(target);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.DrawImage(source, 0, 0, width, height);
        return target;
    }

    private static int CountBrightPixels(Bitmap bitmap, int x, int y, int width, int height)
    {
        int count = 0;
        for (int py = y; py < y + height; py++)
        for (int px = x; px < x + width; px++)
        {
            var pixel = bitmap.GetPixel(px, py);
            if (pixel.A > 32 && pixel.R > 96)
                count++;
        }

        return count;
    }

    private static Rectangle GetBrightBounds(Bitmap bitmap)
    {
        int minX = bitmap.Width;
        int minY = bitmap.Height;
        int maxX = -1;
        int maxY = -1;

        for (int y = 0; y < bitmap.Height; y++)
        for (int x = 0; x < bitmap.Width; x++)
        {
            var pixel = bitmap.GetPixel(x, y);
            if (pixel.A <= 32 || pixel.R <= 96)
                continue;

            minX = Math.Min(minX, x);
            minY = Math.Min(minY, y);
            maxX = Math.Max(maxX, x);
            maxY = Math.Max(maxY, y);
        }

        return maxX < 0
            ? Rectangle.Empty
            : Rectangle.FromLTRB(minX, minY, maxX + 1, maxY + 1);
    }
}
