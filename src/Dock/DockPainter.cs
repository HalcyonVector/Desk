// Draws the dock: smoked glass that takes its colour from the wallpaper.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

class DockPainter : IDisposable
{
    static readonly Color Amber = Color.FromArgb(255, 190, 92);
    static readonly Color Quiet = Color.FromArgb(190, 255, 255, 255);

    readonly float scale;
    readonly Font time, date, glyph, tip;
    Color glass = Color.FromArgb(20, 27, 31);

    public Color Glass { get { return glass; } }

    public DockPainter(float scale)
    {
        this.scale = scale;
        time = new Font("Segoe UI Semibold", 14 * scale, GraphicsUnit.Pixel);
        date = new Font("Segoe UI", 12 * scale, GraphicsUnit.Pixel);
        tip = new Font("Segoe UI Semibold", 13 * scale, GraphicsUnit.Pixel);
        glyph = GlyphFont(16 * scale);
    }

    public static Font GlyphFont(float size)
    {
        var font = new Font("Segoe Fluent Icons", size, GraphicsUnit.Pixel);
        return font.Name == "Segoe Fluent Icons" ? font : new Font("Segoe MDL2 Assets", size, GraphicsUnit.Pixel); // Windows 10
    }

    public void Dispose()
    {
        time.Dispose();
        date.Dispose();
        tip.Dispose();
        glyph.Dispose();
    }

    // The wallpaper's own tint, taken down to a shade that white text reads well on.
    public void TakeColour(Image wallpaper) { glass = ShadeOf(wallpaper); }

    public static Color ShadeOf(Image wallpaper)
    {
        using (var small = new Bitmap(8, 8, PixelFormat.Format24bppRgb))
        {
            using (var g = Graphics.FromImage(small))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.DrawImage(wallpaper, 0, 0, 8, 8);
            }
            float red = 0, green = 0, blue = 0;
            for (int i = 0; i < 64; i++)
            {
                var color = small.GetPixel(i % 8, i / 8);
                red += color.R;
                green += color.G;
                blue += color.B;
            }
            float strongest = Math.Max(1, Math.Max(red, Math.Max(green, blue)));
            return Color.FromArgb((int)(16 + 26 * red / strongest), (int)(16 + 26 * green / strongest), (int)(16 + 26 * blue / strongest));
        }
    }

    public int ClockWidth()
    {
        using (var bitmap = new Bitmap(1, 1))
        using (var g = Graphics.FromImage(bitmap))
            return (int)Math.Ceiling(Math.Max(g.MeasureString("00:00 am", time).Width, g.MeasureString("Wed 30 Sep", date).Width));
    }

    public void Draw(Graphics g, float middle, DockLayout layout, DockMotion motion, DockStatus status, bool twentyFour)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        DrawGlass(g, new RectangleF(middle - motion.BarWidth / 2, layout.Bar.Y, motion.BarWidth, layout.Bar.Height));
        DockSlot tipped = null, held = null;
        foreach (var slot in layout.Slots)
        {
            if (slot.Key == motion.TipSlot) tipped = slot;
            if (motion.Of(slot).Held) held = slot;
            else DrawSlot(g, layout, slot, motion.Of(slot), middle, status, twentyFour);
        }
        if (held != null) DrawSlot(g, layout, held, motion.Of(held), middle, status, twentyFour); // above its neighbours
        if (tipped != null && motion.TipShown > 0) DrawTip(g, middle, layout, motion, tipped);
    }

    // Solid, so nothing behind the dock shows through it.
    void DrawGlass(Graphics g, RectangleF bar)
    {
        var edge = new RectangleF(bar.X + .5f, bar.Y + .5f, bar.Width - 1, bar.Height - 1);
        using (var shape = Rounded(edge, 20 * scale))
        using (var fill = new LinearGradientBrush(RectangleF.Inflate(bar, 0, 1), Lighter(glass, .07f), glass, 90f))
        using (var rim = new Pen(Lighter(glass, .17f)))
        {
            g.FillPath(fill, shape);
            g.DrawPath(rim, shape);
        }
    }

    static Color Lighter(Color color, float share)
    {
        return Color.FromArgb(Lift(color.R, share), Lift(color.G, share), Lift(color.B, share));
    }

    static int Lift(int part, float share) { return (int)(part + (255 - part) * share); }

    static Color Fade(Color color, float share) { return Color.FromArgb((int)(color.A * share), color); }

    void DrawHover(Graphics g, RectangleF area, float strength)
    {
        var patch = RectangleF.Inflate(area, 0, -8 * scale);
        using (var shape = Rounded(patch, 10 * scale))
        using (var fill = new SolidBrush(Color.FromArgb((int)(28 * strength), 255, 255, 255))) g.FillPath(fill, shape);
    }

    void DrawSlot(Graphics g, DockLayout layout, DockSlot slot, SlotMotion motion, float middle, DockStatus status, bool twentyFour)
    {
        var area = new RectangleF(middle + motion.X.Value - slot.Area.Width / 2f, slot.Area.Y, slot.Area.Width, slot.Area.Height);
        if (slot.Part != DockPart.App && motion.Hover.Value > 0) DrawHover(g, area, motion.Hover.Value);
        switch (slot.Part)
        {
            case DockPart.App: DrawApp(g, layout, slot.App, motion, area); break;
            case DockPart.Start: DrawStart(g, area); break;
            case DockPart.Add: DrawGlyph(g, "\uE710", area, Color.White); break;
            case DockPart.Settings: DrawGlyph(g, "\uE713", area, Color.White); break;
            case DockPart.HiddenIcons: DrawGlyph(g, "\uE70E", area, Quiet); break;
            case DockPart.Status: DrawStatus(g, area, status); break;
            case DockPart.Notices: DrawBell(g, area, status); break;
            case DockPart.Clock: DrawClock(g, area, twentyFour); break;
            case DockPart.Divider: DrawLine(g, area, 18); break;
            case DockPart.Desktop: DrawLine(g, area, 14); break;
        }
    }

    // Under the pointer an icon grows, but never past the edge of the bar. Pressing pushes it back in.
    void DrawApp(Graphics g, DockLayout layout, DockApp app, SlotMotion motion, RectangleF area)
    {
        float swell = 1 + DockMotion.MostSwell * motion.Swell.Value;
        float size = layout.Icon * motion.Size.Value * swell * (1 - .14f * motion.Press.Value);
        float centre = area.X + area.Width / 2;
        if (size < 1) return;
        float top = area.Y + (area.Height - size) / 2 - (2 + 12 * motion.Jump) * scale;
        var place = new RectangleF(centre - size / 2, top, size, size);
        var icon = app.IsExplorer && GlassFolders.AnyGlass ? GlassFolderIcon.Explorer : app.Icon;
        using (var shape = Rounded(place, size * .26f)) DrawIcon(g, icon, place, shape);
        if (app.Windows.Count > 0) DrawMark(g, app, motion, centre, area.Bottom);
    }

    void DrawIcon(Graphics g, Bitmap icon, RectangleF place, GraphicsPath shape)
    {
        bool logo = icon == null || icon.GetPixel(0, 0).A == 0; // not a picture that fills its own tile
        if (logo)
            using (var tile = new SolidBrush(Lighter(glass, .13f))) g.FillPath(tile, shape);
        if (icon == null) return;
        // Full pictures are cut a little closer, as some come with a pale line around them.
        float cut = logo ? 0 : place.Width * .045f;
        var whole = RectangleF.Inflate(place, cut, cut);
        // The outline is softened by painting with the icon, as clipping to it would leave jagged corners.
        using (var paint = new TextureBrush(icon, WrapMode.TileFlipXY))
        {
            paint.TranslateTransform(whole.X, whole.Y);
            paint.ScaleTransform(whole.Width / icon.Width, whole.Height / icon.Height);
            g.FillPath(paint, shape);
        }
    }

    // A dot for an open app, which stretches into a line for the one in use.
    void DrawMark(Graphics g, DockApp app, SlotMotion motion, float centre, float bottom)
    {
        float width = (5 + 11 * motion.Mark.Value) * scale, height = 3.5f * scale;
        var mark = new RectangleF(centre - width / 2, bottom - 7 * scale, width, height);
        var color = app.WantsYou ? Amber : Color.FromArgb((int)(Quiet.A + (255 - Quiet.A) * Math.Max(0, Math.Min(1, motion.Mark.Value))), 255, 255, 255);
        using (var shape = Rounded(mark, height / 2))
        using (var fill = new SolidBrush(color)) g.FillPath(fill, shape);
    }

    void DrawStart(Graphics g, RectangleF area)
    {
        float pane = 8.5f * scale, gap = 2 * scale;
        float left = area.X + (area.Width - pane * 2 - gap) / 2, top = area.Y + (area.Height - pane * 2 - gap) / 2;
        for (int i = 0; i < 4; i++)
        {
            var square = new RectangleF(left + i % 2 * (pane + gap), top + i / 2 * (pane + gap), pane, pane);
            using (var shape = Rounded(square, 1.5f * scale)) g.FillPath(Brushes.White, shape);
        }
    }

    void DrawStatus(Graphics g, RectangleF area, DockStatus status)
    {
        float third = area.Width / 3;
        DrawGlyph(g, status.NetworkGlyph, new RectangleF(area.X, area.Y, third, area.Height), Color.White);
        DrawGlyph(g, status.VolumeGlyph, new RectangleF(area.X + third, area.Y, third, area.Height), Color.White);
        var battery = new RectangleF(area.X + third * 2, area.Y, third, area.Height);
        DrawGlyph(g, status.BatteryGlyph, battery, status.BatteryLow ? Amber : Color.White);
    }

    void DrawBell(Graphics g, RectangleF area, DockStatus status)
    {
        DrawGlyph(g, status.NoticesOff ? "\uE7ED" : "\uEA8F", area, status.NoticesOff ? Quiet : Color.White);
        if (!status.NewNotices) return;
        float size = 7 * scale;
        using (var fill = new SolidBrush(Amber))
            g.FillEllipse(fill, area.X + area.Width / 2 + 3 * scale, area.Y + area.Height / 2 - 10 * scale, size, size);
    }

    void DrawClock(Graphics g, RectangleF area, bool twentyFour)
    {
        var now = DateTime.Now;
        var english = System.Globalization.CultureInfo.InvariantCulture;
        string hour = twentyFour ? now.ToString("HH:mm", english) : now.ToString("h:mm tt", english).ToLowerInvariant();
        float middle = area.Y + area.Height / 2f;
        var top = new RectangleF(area.X - 6, middle - 19 * scale, area.Width + 12, 20 * scale);
        var below = new RectangleF(area.X - 6, middle + scale, area.Width + 12, 18 * scale);
        using (var format = new StringFormat { Alignment = StringAlignment.Center })
        using (var quiet = new SolidBrush(Quiet))
        {
            g.DrawString(hour, time, Brushes.White, top, format);
            g.DrawString(now.ToString("ddd d MMM", english), date, quiet, below, format);
        }
    }

    void DrawLine(Graphics g, RectangleF area, float tall)
    {
        float middle = area.X + area.Width / 2f, half = tall * scale / 2, centre = area.Y + area.Height / 2f;
        using (var pen = new Pen(Color.FromArgb(70, 255, 255, 255), 1.5f * scale))
            g.DrawLine(pen, middle, centre - half, middle, centre + half);
    }

    void DrawGlyph(Graphics g, string text, RectangleF area, Color color)
    {
        using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        using (var brush = new SolidBrush(color)) g.DrawString(text, glyph, brush, RectangleF.Inflate(area, 6, 0), format);
    }

    void DrawTip(Graphics g, float middle, DockLayout layout, DockMotion motion, DockSlot slot)
    {
        float shown = Math.Max(0, Math.Min(1, motion.TipShown));
        var text = g.MeasureString(motion.TipText, tip, (int)(260 * scale), StringFormat.GenericDefault);
        float width = text.Width + 16 * scale, height = 28 * scale;
        float left = Math.Max(1, Math.Min(middle * 2 - width - 1, middle + motion.Of(slot).X.Value - width / 2));
        var area = new RectangleF(left, layout.Bar.Y - height - (6 - 8 * (1 - motion.TipShown)) * scale, width, height);
        using (var shape = Rounded(area, 9 * scale))
        using (var fill = new SolidBrush(Color.FromArgb((int)(245 * shown), glass)))
        using (var rim = new Pen(Color.FromArgb((int)(36 * shown), 255, 255, 255)))
        using (var ink = new SolidBrush(Fade(Color.White, shown)))
        using (var format = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap,
        })
        {
            g.FillPath(fill, shape);
            g.DrawPath(rim, shape);
            g.DrawString(motion.TipText, tip, ink, area, format);
        }
    }

    public static GraphicsPath Rounded(RectangleF area, float radius)
    {
        float corner = Math.Min(radius * 2, Math.Min(area.Width, area.Height));
        var path = new GraphicsPath();
        path.AddArc(area.X, area.Y, corner, corner, 180, 90);
        path.AddArc(area.Right - corner, area.Y, corner, corner, 270, 90);
        path.AddArc(area.Right - corner, area.Bottom - corner, corner, corner, 0, 90);
        path.AddArc(area.X, area.Bottom - corner, corner, corner, 90, 90);
        path.CloseFigure();
        return path;
    }
}
