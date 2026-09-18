using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace TrayTemps;

static class AppIcon
{
    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);

    // Resolutions packed into app.ico. Windows picks the best fit per surface.
    private static readonly int[] FileIconSizes = { 16, 32, 48, 64, 128, 256 };

    private static Icon? _cache;

    public static Icon Create() => _cache ??= BuildWindowIcon();

    private static Icon BuildWindowIcon()
    {
        using var bmp = RenderBitmap(64);
        var hIcon = bmp.GetHicon();
        try { return (Icon)Icon.FromHandle(hIcon).Clone(); }
        finally { DestroyIcon(hIcon); }
    }

    // Regenerates the embedded application icon (app.ico) from the same vector
    // design as the window icon. Invoke once from a throwaway test or script to
    // refresh the asset after changing the design; not used at runtime.
    internal static void WriteIcoFile(string path) =>
        File.WriteAllBytes(path, BuildIcoBytes(FileIconSizes));

    internal static byte[] BuildIcoBytes(params int[] sizes)
    {
        var frames = sizes.Select(EncodePng).ToArray();

        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);

        w.Write((short)0);             // reserved
        w.Write((short)1);             // type: icon
        w.Write((short)frames.Length); // image count

        int offset = 6 + frames.Length * 16;
        foreach (var (size, data) in frames)
        {
            w.Write((byte)(size >= 256 ? 0 : size)); // width (0 means 256)
            w.Write((byte)(size >= 256 ? 0 : size)); // height
            w.Write((byte)0);   // palette size
            w.Write((byte)0);   // reserved
            w.Write((short)1);  // color planes
            w.Write((short)32); // bits per pixel
            w.Write(data.Length);
            w.Write(offset);
            offset += data.Length;
        }

        foreach (var (_, data) in frames)
            w.Write(data);

        w.Flush();
        return ms.ToArray();
    }

    private static (int Size, byte[] Data) EncodePng(int size)
    {
        using var bmp = RenderBitmap(size);
        using var ms = new MemoryStream();
        bmp.Save(ms, ImageFormat.Png);
        return (size, ms.ToArray());
    }

    internal static Bitmap RenderBitmap(int size)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.Clear(Color.Transparent);

        float s = size;
        DrawBadge(g, s);
        DrawThermometer(g, s, size);
        return bmp;
    }

    private static void DrawBadge(Graphics g, float s)
    {
        float margin = s * 0.035f;
        float d = s - margin * 2f;
        var rect = new RectangleF(margin, margin, d, d);

        using (var fill = new LinearGradientBrush(
            new PointF(margin, margin),
            new PointF(margin + d, margin + d),
            Color.FromArgb(40, 158, 255),
            Color.FromArgb(0, 92, 214)))
        {
            g.FillEllipse(fill, rect);
        }

        // Top sheen, clipped to the coin.
        var state = g.Save();
        using (var clip = new GraphicsPath())
        {
            clip.AddEllipse(rect);
            g.SetClip(clip);

            float inset = d * 0.10f;
            var glossRect = new RectangleF(
                rect.X + inset,
                rect.Y + inset * 0.5f,
                rect.Width - inset * 2f,
                rect.Height * 0.55f);
            using var gloss = new LinearGradientBrush(
                new PointF(0, glossRect.Top),
                new PointF(0, glossRect.Bottom),
                Color.FromArgb(70, 255, 255, 255),
                Color.FromArgb(0, 255, 255, 255));
            g.FillEllipse(gloss, glossRect);
        }
        g.Restore(state);

        // Outer rim for definition on light backgrounds, plus a faint inner light ring.
        float rim = Math.Max(1f, s * 0.012f);
        using (var pen = new Pen(Color.FromArgb(120, 0, 64, 150), rim))
            g.DrawEllipse(pen, rect);

        float ringInset = rim * 1.2f;
        using (var pen = new Pen(Color.FromArgb(45, 255, 255, 255), Math.Max(1f, s * 0.01f)))
            g.DrawEllipse(pen, rect.X + ringInset, rect.Y + ringInset,
                rect.Width - ringInset * 2f, rect.Height - ringInset * 2f);
    }

    private static void DrawThermometer(Graphics g, float s, int size)
    {
        float cx = s * 0.5f;
        float tubeW = s * 0.135f;
        float bulbR = s * 0.125f;
        float tubeTop = s * 0.5f - s * 0.285f;
        float bulbCy = s * 0.5f + s * 0.205f;

        using var shape = ThermometerPath(cx, tubeW, bulbR, tubeTop, bulbCy);

        // Soft drop shadow lifts the white glyph off the coin (skip at tiny sizes).
        if (size >= 32)
        {
            var state = g.Save();
            g.TranslateTransform(0, s * 0.015f);
            using var shadow = new SolidBrush(Color.FromArgb(70, 0, 38, 90));
            g.FillPath(shadow, shape);
            g.Restore(state);
        }

        using (var white = new SolidBrush(Color.White))
            g.FillPath(white, shape);

        // Tick marks read as a thermometer; only legible at larger sizes.
        if (size >= 48)
        {
            using var tickPen = new Pen(Color.FromArgb(150, 0, 92, 214), Math.Max(1f, s * 0.012f))
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
            };
            float tx0 = cx - tubeW * 0.5f + tubeW * 0.20f;
            float tx1 = cx - tubeW * 0.5f + tubeW * 0.62f;
            for (int i = 1; i <= 3; i++)
            {
                float ty = tubeTop + (bulbCy - tubeTop) * (0.16f + 0.15f * i);
                g.DrawLine(tickPen, tx0, ty, tx1, ty);
            }
        }
    }

    private static GraphicsPath ThermometerPath(float cx, float tubeW, float bulbR, float tubeTop, float bulbCy)
    {
        var path = new GraphicsPath { FillMode = FillMode.Winding };
        float r = tubeW / 2f;
        var tube = new RectangleF(cx - r, tubeTop, tubeW, bulbCy - tubeTop);

        AddRoundedRect(path, tube, r);
        path.AddEllipse(cx - bulbR, bulbCy - bulbR, bulbR * 2f, bulbR * 2f);
        return path;
    }

    private static void AddRoundedRect(GraphicsPath path, RectangleF rc, float r)
    {
        float d = r * 2f;
        path.StartFigure();
        path.AddArc(rc.X, rc.Y, d, d, 180, 90);
        path.AddArc(rc.Right - d, rc.Y, d, d, 270, 90);
        path.AddArc(rc.Right - d, rc.Bottom - d, d, d, 0, 90);
        path.AddArc(rc.X, rc.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
    }
}
