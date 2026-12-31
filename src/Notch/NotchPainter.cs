// Draws the notch: a dark tab that grows out of the top edge of the screen.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;

class NotchPainter : IDisposable
{
    public const float Flare = 9; // the small curves where it meets the edge of the screen
    public static readonly NotchButton Dismiss = new NotchButton { Area = new RectangleF(380, 26, 30, 32) }; // a reminder's

    readonly float scale;
    readonly NotchPen pen;
    readonly NotchLight light;
    Color glass = Color.FromArgb(10, 14, 16);

    public NotchPainter(float scale)
    {
        this.scale = scale;
        pen = new NotchPen(scale);
        light = new NotchLight(scale);
    }

    public void Dispose()
    {
        pen.Dispose();
        light.Dispose();
    }

    // Darker than the dock, so it reads as part of the screen's own frame.
    public void TakeColour(Image wallpaper)
    {
        var shade = DockPainter.ShadeOf(wallpaper);
        glass = Color.FromArgb(shade.R * 4 / 10, shade.G * 4 / 10, shade.B * 4 / 10);
        light.TakeWallpaper(wallpaper);
        pen.Desktop = light.Desktop;
    }

    public void Draw(Graphics g, float middle, NotchMotion motion, NotchNews news, NotchPages pages, NotchButton over)
    {
        pen.Begin(g);
        pen.Over = over;
        pen.Accent = NotchPen.Mint;
        float width = motion.Width * scale, height = motion.Height * scale;
        g.TranslateTransform(0, -(1 - Math.Min(1, motion.Drop)) * (height + 4 * scale));
        using (var shape = Shape(middle - width / 2, width, height))
        {
            using (var fill = new SolidBrush(glass)) g.FillPath(fill, shape);
            DrawLight(g, shape, middle, motion, news, pages);
            using (var rim = new Pen(Color.FromArgb(34, 255, 255, 255))) g.DrawPath(rim, shape);
            g.SetClip(shape); // what it holds appears as it opens
        }
        if (Begin(motion, NotchFace.Pill, middle)) DrawPill(motion.Width, news, pages.Badge());
        if (Begin(motion, NotchFace.Track, middle)) DrawTrack(news.Track);
        if (Begin(motion, NotchFace.Notice, middle)) DrawNotice(news, true);
        if (Begin(motion, NotchFace.Waiting, middle)) DrawNotice(news, false);
        if (Begin(motion, NotchFace.Open, middle)) pages.Draw(pen, motion);
        g.ResetClip();
        g.ResetTransform();
    }

    // Dark at the top, where it grows out of the screen's frame, with the picture coming up below.
    void DrawLight(Graphics g, GraphicsPath shape, float middle, NotchMotion motion, NotchNews news, NotchPages pages)
    {
        float open = motion.Shown(NotchFace.Open), left = middle - NotchPage.Width * scale / 2;
        if (open <= 0) return;
        light.PaintWallpaper(g, shape, left, motion.Height * scale, open);
        light.PaintCover(g, shape, left, news.Track, open * motion.PageShown(NotchPages.MusicTab));
        pen.Accent = pages.AccentAt(motion.Tab);
        float shade = 78 * scale;
        using (var dark = new LinearGradientBrush(new RectangleF(0, -2, 1, shade), Color.Black, Color.Black, 90f))
        {
            dark.InterpolationColors = new ColorBlend
            {
                Colors = new[] { Shade(open, 250), Shade(open, 170), Shade(open, 0) },
                Positions = new[] { 0, .5f, 1 },
            };
            g.SetClip(shape);
            g.FillRectangle(dark, left - 20 * scale, 0, (NotchPage.Width + 40) * scale, shade - 3);
            g.ResetClip();
        }
    }

    Color Shade(float open, int strength) { return Color.FromArgb((int)(strength * open), glass); }

    // What a face holds stays where it belongs at its full size, so nothing slides about while it grows.
    bool Begin(NotchMotion motion, NotchFace face, float middle)
    {
        pen.Strength = motion.Shown(face);
        float width = face == NotchFace.Pill ? motion.Width : NotchMotion.WidthOf(face);
        pen.X = middle - width * scale / 2;
        return pen.Strength > 0;
    }

    GraphicsPath Shape(float x, float width, float height)
    {
        float flare = Flare * scale, round = Math.Min(height * .5f, 26 * scale), right = x + width;
        var path = new GraphicsPath();
        path.AddArc(x - 2 * flare, -1, 2 * flare, 2 * flare, 270, 90);
        path.AddArc(x, height - 2 * round, 2 * round, 2 * round, 180, -90);
        path.AddArc(right - 2 * round, height - 2 * round, 2 * round, 2 * round, 90, -90);
        path.AddArc(right, -1, 2 * flare, 2 * flare, 180, 90);
        path.CloseFigure();
        return path;
    }

    void DrawPill(float width, NotchNews news, NotchBadge badge)
    {
        string time = DateTime.Now.ToString(news.TwentyFour ? "HH:mm" : "h:mm tt", CultureInfo.InvariantCulture);
        pen.Write(time.ToLowerInvariant(), pen.Time, NotchPen.White, new RectangleF(0, 0, width, 32), NotchPen.Middle);
        bool playing = news.Track != null && news.Track.Playing;
        if (playing)
        {
            pen.Cover(news.Track, new RectangleF(12, 7, 18, 18), 5);
            float share = (float)(news.Track.Position / Math.Max(1, news.Track.Length));
            if (news.Track.Length > 0) pen.Ring(new RectangleF(width - 28, 8, 16, 16), share, 2.5f);
        }
        if (badge == null) return;
        var place = new RectangleF(playing ? width - 94 : width - 68, 0, 58, 32);
        pen.Write(badge.Words, pen.Text, badge.Color, place, NotchPen.Middle);
        if (badge.Dot) pen.Fill(new RectangleF(place.X - 6, 12.5f, 8, 8), 4, badge.Color);
    }

    void DrawTrack(NotchTrack track)
    {
        if (track == null) return;
        pen.Cover(track, new RectangleF(14, 8, 28, 28), 7);
        bool artist = track.Artist.Length > 0;
        pen.Write(track.Title, pen.Strong, NotchPen.White, 52, artist ? 3 : 0, 262, artist ? 22 : 44);
        if (artist) pen.Write(track.Artist, pen.Small, NotchPen.Quiet, 52, 22, 262, 18);
    }

    void DrawNotice(NotchNews news, bool full)
    {
        if (news.Notices.Count == 0) return;
        var notice = news.Notices[news.Notices.Count - 1];
        var colour = notice.Colour.IsEmpty ? NotchPen.Mint : notice.Colour;
        if (!full)
        {
            pen.Write(notice.Glyph, pen.Glyph, colour, new RectangleF(12, 0, 24, 34), NotchPen.Middle);
            pen.Write(notice.Title, pen.Strong, NotchPen.White, 40, 0, 246, 34);
            return;
        }
        var bell = new RectangleF(20, 20, 44, 44);
        pen.Fill(bell, 14, Color.FromArgb(40, colour));
        pen.Write(notice.Glyph, pen.BigGlyph, colour, bell, NotchPen.Middle);
        pen.IconButton(Dismiss.Area, "\uE8BB", pen.SmallGlyph, NotchPen.Quiet);
        string note = notice.Note.Replace("\n", ", ");
        bool two = note.Length > 0;
        pen.Write(notice.Title, pen.Strong, NotchPen.White, 78, two ? 18 : 20, 296, two ? 24 : 44);
        if (two) pen.Write(note, pen.Text, NotchPen.Quiet, 78, 42, 296, 22);
    }
}
