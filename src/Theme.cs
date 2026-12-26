// Colors, type, icons and the arcX mark.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

internal static class Theme
{
    public static bool Dark;
    public static Color Page = Color.White;
    public static Color Rail = Color.FromArgb(243, 244, 246);
    public static Color RailOn = Color.White;
    public static Color RailHover = Color.FromArgb(233, 235, 239);
    public static Color Field = Color.White;
    public static Color Hover = Color.FromArgb(243, 244, 246);
    public static Color Ink = Color.FromArgb(23, 25, 30);
    public static Color Muted = Color.FromArgb(91, 96, 107);
    public static Color Faint = Color.FromArgb(112, 117, 128);
    public static Color Hairline = Color.FromArgb(230, 232, 236);
    public static Color Edge = Color.FromArgb(203, 207, 214);
    public static Color Off = Color.FromArgb(158, 164, 175);
    public static Color Disabled = Color.FromArgb(226, 228, 233);

    public static void UseDark()
    {
        Dark = true;
        Page = Color.FromArgb(28, 30, 35);
        Rail = Color.FromArgb(20, 21, 25);
        RailOn = Color.FromArgb(42, 45, 53);
        RailHover = Color.FromArgb(32, 34, 40);
        Field = Color.FromArgb(38, 41, 48);
        Hover = Color.FromArgb(50, 54, 63);
        Ink = Color.FromArgb(240, 241, 244);
        Muted = Color.FromArgb(171, 176, 187);
        Faint = Color.FromArgb(148, 154, 166);
        Hairline = Color.FromArgb(48, 51, 59);
        Edge = Color.FromArgb(70, 75, 86);
        Off = Color.FromArgb(92, 98, 111);
        Disabled = Color.FromArgb(50, 54, 63);
    }

    // Each mode has one color, used for its banner, its badge and the main button. White text reads on all of them.
    private static readonly Color[] Tones = { Color.FromArgb(32, 84, 214), Color.FromArgb(101, 52, 196), Color.FromArgb(10, 112, 80), Color.FromArgb(150, 82, 8), Color.FromArgb(190, 48, 40) };
    public static Color Tone(Mode mode) { return Tones[(int)mode]; }
    public static Color Accent = Tones[0];
    // The accent for lines and icons on the page, light enough to see on dark.
    public static Color AccentInk { get { return Dark ? Mix(Accent, Color.White, 0.5f) : Accent; } }

    public static Color Mix(Color a, Color b, float amount)
    {
        return Color.FromArgb((int)(a.R + (b.R - a.R) * amount), (int)(a.G + (b.G - a.G) * amount), (int)(a.B + (b.B - a.B) * amount));
    }

    // Follows Settings > Personalization > Colors > app mode.
    public static bool WindowsUsesDark()
    {
        if (SystemInformation.HighContrast) return false;
        try
        {
            object value = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
            return value is int && (int)value == 0;
        }
        catch (System.Security.SecurityException) { return false; }
        catch (IOException) { return false; }
    }

    // Only the arcX mark uses the brand gradient.
    private static readonly Color[] Brand = { Color.FromArgb(116, 220, 239), Color.FromArgb(233, 109, 208), Color.FromArgb(245, 75, 73) };

    public static float Scale = 1f;
    public static int Px(float value) { return (int)Math.Round(value * Scale); }

    public static Font Font(float size) { return new Font("Segoe UI", size, FontStyle.Regular); }
    public static Font Strong(float size) { return new Font("Segoe UI Semibold", size, FontStyle.Regular); }

    // Windows 11 has a display cut of Segoe UI for large text.
    public static Font Display(float size)
    {
        var font = new Font("Segoe UI Variable Display Semib", size, FontStyle.Regular);
        if (font.Name.StartsWith("Segoe UI Variable", StringComparison.Ordinal)) return font;
        font.Dispose();
        return Strong(size);
    }

    public static GraphicsPath Round(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0) { path.AddRectangle(r); return path; }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static LinearGradientBrush Gradient(Rectangle bounds, Color[] stops, float angle)
    {
        var brush = new LinearGradientBrush(new Rectangle(bounds.X - 1, bounds.Y - 1, bounds.Width + 2, bounds.Height + 2), stops[0], stops[stops.Length - 1], angle);
        var blend = new ColorBlend(stops.Length) { Colors = stops };
        var positions = new float[stops.Length];
        for (int i = 0; i < stops.Length; i++) positions[i] = i / (float)(stops.Length - 1);
        blend.Positions = positions;
        brush.InterpolationColors = blend;
        return brush;
    }

    // Line icons on a 24 x 24 grid, stroked in one color.
    public static void DrawIcon(Graphics g, string name, RectangleF box, Color color)
    {
        var state = g.Save();
        g.TranslateTransform(box.X, box.Y);
        g.ScaleTransform(box.Width / 24f, box.Height / 24f);
        using (var pen = new Pen(color, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        using (var path = new GraphicsPath())
        {
            switch (name)
            {
                case "globe":
                    path.AddEllipse(3, 3, 18, 18); path.StartFigure(); path.AddEllipse(8, 3, 8, 18);
                    Line(path, 3, 12, 21, 12); break;
                case "shield":
                    path.AddBezier(12, 21.5f, 6, 19, 4, 15.5f, 4, 11.5f); path.AddLine(4, 11.5f, 4, 5.5f); path.AddLine(4, 5.5f, 12, 2.5f);
                    path.AddLine(12, 2.5f, 20, 5.5f); path.AddLine(20, 5.5f, 20, 11.5f); path.AddBezier(20, 11.5f, 20, 15.5f, 18, 19, 12, 21.5f);
                    path.CloseFigure(); Line(path, 8.5f, 12, 11, 14.5f, 15.5f, 9.5f); break;
                case "chip":
                    path.AddPath(Round(new RectangleF(6, 6, 12, 12), 2), false); path.AddRectangle(new RectangleF(10, 10, 4, 4));
                    foreach (float p in new[] { 9.5f, 14.5f }) { Line(path, p, 2.5f, p, 6); Line(path, p, 18, p, 21.5f); Line(path, 2.5f, p, 6, p); Line(path, 18, p, 21.5f, p); }
                    break;
                case "drive":
                    path.AddEllipse(4, 3, 16, 6); path.StartFigure(); path.AddArc(4, 9, 16, 6, 180, -180);
                    Line(path, 4, 6, 4, 18); path.StartFigure(); path.AddArc(4, 15, 16, 6, 180, -180); Line(path, 20, 6, 20, 18); break;
                case "bolt":
                    path.AddPolygon(new[] { new PointF(13, 2.5f), new PointF(5, 13.5f), new PointF(11, 13.5f), new PointF(10, 21.5f), new PointF(19, 9.8f), new PointF(13, 9.8f) }); break;
                case "person":
                    path.AddEllipse(8, 3.5f, 8, 8); path.StartFigure(); path.AddArc(4, 14.5f, 16, 13, 180, 180); break;
                case "split":
                    path.AddEllipse(2.5f, 8.5f, 7, 7); path.StartFigure(); path.AddEllipse(14.5f, 8.5f, 7, 7); Line(path, 12, 4, 12, 20); break;
                case "window":
                    path.AddPath(Round(new RectangleF(3, 4.5f, 18, 15), 2.5f), false); Line(path, 3, 9, 21, 9); break;
                case "download":
                    Line(path, 12, 3.5f, 12, 15); Line(path, 7, 10.5f, 12, 15.5f, 17, 10.5f); Line(path, 5, 20.5f, 19, 20.5f); break;
                case "refresh":
                    path.AddArc(4, 4, 16, 16, 20, 300); Line(path, 18.6f, 2.8f, 18.6f, 7.2f, 14.2f, 7.2f); break;
                case "eye":
                    path.AddBezier(2, 12, 7, 4.5f, 17, 4.5f, 22, 12); path.AddBezier(22, 12, 17, 19.5f, 7, 19.5f, 2, 12); path.CloseFigure(); path.AddEllipse(9, 9, 6, 6); break;
                case "grid":
                    foreach (float x in new[] { 3.5f, 13.5f }) foreach (float y in new[] { 3.5f, 13.5f }) path.AddPath(Round(new RectangleF(x, y, 7, 7), 1.8f), false);
                    break;
                case "sliders":
                    Line(path, 3, 7, 12, 7); path.AddEllipse(12, 4, 6, 6); Line(path, 18, 7, 21, 7);
                    Line(path, 3, 17, 6, 17); path.AddEllipse(6, 14, 6, 6); Line(path, 12, 17, 21, 17); break;
                case "link":
                    Line(path, 10.5f, 4, 5, 4, 5, 19.5f, 20, 19.5f, 20, 14); Line(path, 14, 3.5f, 20.5f, 3.5f, 20.5f, 10); Line(path, 11, 13, 20, 4); break;
                case "spark":
                    path.AddBezier(11, 4, 12, 10, 14, 12, 20, 13); path.AddBezier(20, 13, 14, 14, 12, 16, 11, 22); path.AddBezier(11, 22, 10, 16, 8, 14, 2, 13); path.AddBezier(2, 13, 8, 12, 10, 10, 11, 4);
                    path.CloseFigure(); Line(path, 19, 2.5f, 19, 7.5f); Line(path, 16.5f, 5, 21.5f, 5); break;
            }
            g.DrawPath(pen, path);
        }
        g.Restore(state);
    }

    private static void Line(GraphicsPath path, params float[] xy)
    {
        path.StartFigure();
        for (int i = 0; i + 3 < xy.Length; i += 2) path.AddLine(xy[i], xy[i + 1], xy[i + 2], xy[i + 3]);
        path.StartFigure();
    }

    // Icon for a web app: its first letter on the service's own color, or one picked from its name.
    public static Bitmap MakeLetter(string name, int size)
    {
        int sum = 0;
        foreach (char c in name) sum = (sum * 31 + c) & 0xFFFF;
        Color fill = Tones[sum % Tones.Length];
        foreach (var known in Apps.Suggestions) if (name.StartsWith(known.Name, StringComparison.OrdinalIgnoreCase)) fill = known.Tone;
        // "Google Calendar" shows C, so apps from one company stay easy to tell apart.
        int space = name.IndexOf(' ');
        char letter = space > 0 && space + 1 < name.Length && char.IsLetter(name[space + 1]) ? name[space + 1] : name[0];
        var bitmap = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using (var path = Round(new RectangleF(0, 0, size - 1, size - 1), size * 0.26f))
            using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);
            using (var font = new Font("Segoe UI Semibold", size * 0.52f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var center = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(letter.ToString().ToUpperInvariant(), font, Brushes.White, new RectangleF(0, 0, size, size), center);
        }
        return bitmap;
    }

    // The arcX mark: two arcs facing away from each other, like the "X" on the site.
    public static Bitmap MakeMark(int size, bool tile)
    {
        var bitmap = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            Color ink = Ink;
            if (tile)
            {
                using (var path = Round(new RectangleF(0, 0, size - 1, size - 1), size * 0.26f))
                using (var brush = Gradient(new Rectangle(0, 0, size, size), Brand, 45f))
                    g.FillPath(brush, path);
                ink = Color.White;
            }
            float inset = tile ? size * 0.24f : size * 0.1f;
            float h = size - inset * 2, stroke = Math.Max(1.5f, size * (tile ? 0.085f : 0.095f));
            float c = size / 2f, arcW = h * 0.9f;
            using (var pen = new Pen(ink, stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                // Two arcs whose apexes meet in the middle: the curved arcX "X".
                g.DrawArc(pen, c - arcW, inset, arcW, h, -58, 116);
                g.DrawArc(pen, c, inset, arcW, h, 122, 116);
            }
        }
        return bitmap;
    }
}
