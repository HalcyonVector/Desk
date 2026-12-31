// The notch's drawing tools. Places are in units at 100%, from the notch's own top left corner.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

class NotchPen : IDisposable
{
    public static Color Mint { get { return Tint.Now; } } // mint until the wallpaper gives another colour
    public static readonly Color White = Color.White;
    public static readonly Color Quiet = Color.FromArgb(204, 255, 255, 255), Dark = Color.FromArgb(12, 30, 26);
    // Panels, and panels under the pointer: nearly solid, so the picture behind never gets into the words.
    public static readonly Color Faint = Color.FromArgb(232, 40, 42, 50), Soft = Color.FromArgb(240, 66, 69, 80);
    public static readonly Color Red = Color.FromArgb(255, 122, 110), Faded = Color.FromArgb(120, 255, 255, 255);
    public static readonly StringFormat Left = Format(StringAlignment.Near), Middle = Format(StringAlignment.Center);
    public static readonly StringFormat Right = Format(StringAlignment.Far), Paragraph = LinesFormat(StringAlignment.Center);
    public static readonly StringFormat LastLines = LinesFormat(StringAlignment.Far);

    public readonly Font Time, Strong, Text, Small, Large, Tiny, Huge, Glyph, BigGlyph, SmallGlyph, HugeGlyph;
    public Graphics Canvas;
    public float X, Strength = 1; // the left edge of what is being drawn, and how visible it is
    public NotchButton Over;
    public Color Accent = Mint; // the light of the tab that is shown
    public Bitmap Desktop; // the wallpaper, small
    readonly float scale;

    public NotchPen(float scale)
    {
        this.scale = scale;
        Time = Type("Segoe UI Semibold", 15);
        Strong = Type("Segoe UI Semibold", 14.5f);
        Text = Type("Segoe UI", 13);
        Small = Type("Segoe UI", 12);
        Large = Type("Segoe UI Semibold", 19);
        Tiny = Type("Segoe UI", 11);
        Huge = Type("Segoe UI Light", 58);
        HugeGlyph = DockPainter.GlyphFont(64 * scale);
        Glyph = DockPainter.GlyphFont(15 * scale);
        BigGlyph = DockPainter.GlyphFont(20 * scale);
        SmallGlyph = DockPainter.GlyphFont(10 * scale);
    }

    Font Type(string name, float size) { return new Font(name, size * scale, GraphicsUnit.Pixel); }

    static StringFormat Format(StringAlignment side)
    {
        return new StringFormat(StringFormatFlags.NoWrap)
        {
            Alignment = side,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
        };
    }

    static StringFormat LinesFormat(StringAlignment side)
    {
        return new StringFormat(StringFormatFlags.LineLimit)
        {
            LineAlignment = side,
            Trimming = StringTrimming.EllipsisCharacter,
        };
    }

    public void Dispose()
    {
        var all = new[] { Time, Strong, Text, Small, Large, Tiny, Huge, Glyph, BigGlyph, SmallGlyph, HugeGlyph };
        foreach (var font in all) font.Dispose();
    }

    public void Begin(Graphics canvas)
    {
        Canvas = canvas;
        canvas.SmoothingMode = SmoothingMode.AntiAlias;
        canvas.InterpolationMode = InterpolationMode.HighQualityBicubic;
        canvas.PixelOffsetMode = PixelOffsetMode.HighQuality;
        canvas.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
    }

    public bool IsOver(RectangleF area) { return Over != null && Over.Area == area; }

    public RectangleF At(RectangleF area)
    {
        return new RectangleF(X + area.X * scale, area.Y * scale, area.Width * scale, area.Height * scale);
    }

    Color Ink(Color color) { return Color.FromArgb((int)(color.A * Strength), color); }

    public void Write(string words, Font font, Color color, RectangleF area, StringFormat format)
    {
        using (var ink = new SolidBrush(Ink(color))) Canvas.DrawString(words, font, ink, At(area), format);
    }

    public void Write(string words, Font font, Color color, float left, float top, float width, float height)
    {
        Write(words, font, color, new RectangleF(left, top, width, height), Left);
    }

    public void Fill(RectangleF area, float round, Color color)
    {
        if (area.Width <= 0 || area.Height <= 0) return;
        using (var ink = new SolidBrush(Ink(color)))
        {
            if (round == 0) Canvas.FillRectangle(ink, At(area));
            else
                using (var shape = DockPainter.Rounded(At(area), round * scale)) Canvas.FillPath(ink, shape);
        }
    }

    public void Outline(RectangleF area, float round, Color color, bool dashed)
    {
        using (var shape = DockPainter.Rounded(At(area), round * scale))
        using (var line = new Pen(Ink(color), 1.4f * scale))
        {
            if (dashed) line.DashPattern = new[] { 4f, 3f };
            Canvas.DrawPath(line, shape);
        }
    }

    // A button with words on it. It lights up under the pointer.
    public void Chip(RectangleF area, string words, bool chosen)
    {
        Fill(area, 9, chosen ? Accent : IsOver(area) ? Soft : Faint);
        var inside = new RectangleF(area.X + 8, area.Y, area.Width - 16, area.Height);
        Write(words, Text, chosen ? Dark : White, inside, Middle);
    }

    public void IconButton(RectangleF area, string glyph, Font font, Color color)
    {
        if (IsOver(area)) Fill(area, 9, Soft);
        Write(glyph, font, color, area, Middle);
    }

    // A round button with its name below.
    public void RoundButton(RectangleF area, string glyph, string words, Color back, Color ink)
    {
        Fill(area, area.Width / 2, back);
        if (IsOver(area)) Fill(area, area.Width / 2, Color.FromArgb(50, White));
        Write(glyph, BigGlyph, ink, area, Middle);
        Write(words, Small, White, new RectangleF(area.X - 20, area.Bottom + 6, area.Width + 40, 18), Middle);
    }

    // stops: where each colour is, from 0 to 1.
    public void Gradient(RectangleF area, float round, Color[] colors, float[] stops)
    {
        var place = At(area);
        using (var shape = DockPainter.Rounded(place, round * scale))
        using (var paint = new LinearGradientBrush(place, Color.Black, Color.Black, LinearGradientMode.Horizontal))
        {
            var inks = Array.ConvertAll(colors, color => Ink(color));
            paint.InterpolationColors = new ColorBlend { Colors = inks, Positions = stops };
            Canvas.FillPath(paint, shape);
        }
    }

    // A strip that is full up to its level, as on a mixing desk.
    public void Level(RectangleF area, float round, float share, Color color)
    {
        Fill(area, round, Soft);
        var full = At(new RectangleF(area.X, area.Bottom - area.Height * share, area.Width, area.Height * share));
        var before = Canvas.Save();
        Canvas.IntersectClip(full);
        Fill(area, round, color);
        Canvas.Restore(before);
    }

    // done: from 0 to 1. The knob shows only under the pointer.
    public void Slider(RectangleF line, float done, Color color, bool knob)
    {
        done = Math.Max(0, Math.Min(1, done));
        Fill(line, line.Height / 2, Color.FromArgb(46, 255, 255, 255));
        var full = new RectangleF(line.X, line.Y, line.Width * done, line.Height);
        if (done > 0) Fill(full, line.Height / 2, color);
        if (knob) Fill(new RectangleF(full.Right - 6, line.Y + line.Height / 2 - 6, 12, 12), 6, White);
    }

    public void Ring(RectangleF area, float share, float thick)
    {
        var place = At(area);
        using (var rest = new Pen(Ink(Color.FromArgb(60, 255, 255, 255)), thick * scale)) Canvas.DrawEllipse(rest, place);
        using (var done = new Pen(Ink(Accent), thick * scale) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            Canvas.DrawArc(done, place, -90, Math.Max(1, 360 * share));
    }

    public void Picture(Bitmap picture, RectangleF where, float round)
    {
        var area = At(where);
        using (var look = new ImageAttributes())
        using (var shape = DockPainter.Rounded(area, round * scale))
        {
            look.SetColorMatrix(new ColorMatrix { Matrix33 = Strength });
            var whole = new Rectangle(0, 0, picture.Width, picture.Height);
            using (var paint = new TextureBrush(picture, whole, look))
            {
                paint.TranslateTransform(area.X, area.Y);
                paint.ScaleTransform(area.Width / whole.Width, area.Height / whole.Height);
                Canvas.FillPath(paint, shape);
            }
        }
    }

    public void Cover(NotchTrack track, RectangleF area, float round)
    {
        if (track != null && track.Cover != null)
        {
            Picture(track.Cover, area, round);
            return;
        }
        Fill(area, round, Color.FromArgb(30, 255, 255, 255));
        Write("\uE8D6", area.Width > 40 ? BigGlyph : Glyph, Quiet, area, Middle);
    }
}
