// Draws the notch: a dark tab that grows out of the top edge of the screen.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;

class NotchPainter : IDisposable
{
    public const float Flare = 9; // the small curves where it meets the edge of the screen
    static readonly CultureInfo English = CultureInfo.InvariantCulture;
    static readonly Color Mint = Color.FromArgb(142, 224, 203), Quiet = Color.FromArgb(178, 255, 255, 255);
    static readonly StringFormat Left = Format(StringAlignment.Near), Middle = Format(StringAlignment.Center);
    static readonly StringFormat Right = Format(StringAlignment.Far);

    readonly float scale;
    readonly Font time, strong, text, small, glyph, bigGlyph, closeGlyph;
    Color glass = Color.FromArgb(10, 14, 16);
    Graphics g;
    float x, strength; // the left edge of the notch, and how visible what is being drawn is

    public NotchPainter(float scale)
    {
        this.scale = scale;
        time = Type("Segoe UI Semibold", 15);
        strong = Type("Segoe UI Semibold", 14.5f);
        text = Type("Segoe UI", 13);
        small = Type("Segoe UI", 12);
        glyph = DockPainter.GlyphFont(15 * scale);
        bigGlyph = DockPainter.GlyphFont(20 * scale);
        closeGlyph = DockPainter.GlyphFont(10 * scale);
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

    public void Dispose()
    {
        foreach (var font in new[] { time, strong, text, small, glyph, bigGlyph, closeGlyph }) font.Dispose();
    }

    // Darker than the dock, so it reads as part of the screen's own frame.
    public void TakeColour(Image wallpaper)
    {
        var shade = DockPainter.ShadeOf(wallpaper);
        glass = Color.FromArgb(shade.R * 4 / 10, shade.G * 4 / 10, shade.B * 4 / 10);
    }

    public void Draw(Graphics canvas, float middle, NotchMotion motion, NotchNews news, NotchButton over)
    {
        g = canvas;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        float width = motion.Width * scale, height = motion.Height * scale;
        x = middle - width / 2;
        g.TranslateTransform(0, -(1 - Math.Min(1, motion.Drop)) * (height + 4 * scale));
        using (var shape = Shape(width, height))
        {
            using (var fill = new SolidBrush(glass)) g.FillPath(fill, shape);
            using (var rim = new Pen(Color.FromArgb(34, 255, 255, 255))) g.DrawPath(rim, shape);
            g.SetClip(shape); // what it holds appears as it opens
        }
        DrawTime(motion, news);
        if (Begin(motion, NotchFace.Pill, middle)) DrawPill(motion.Width, news);
        if (Begin(motion, NotchFace.Track, middle)) DrawTrack(news.Track);
        if (Begin(motion, NotchFace.Notice, middle)) DrawNotice(news, true, over);
        if (Begin(motion, NotchFace.Waiting, middle)) DrawNotice(news, false, null);
        if (Begin(motion, NotchFace.Open, middle)) DrawOpen(news, over);
        g.ResetClip();
        g.ResetTransform();
    }

    // What a face holds stays where it belongs at its full size, so nothing slides about while it grows.
    bool Begin(NotchMotion motion, NotchFace face, float middle)
    {
        strength = motion.Shown(face);
        float width = face == NotchFace.Pill ? motion.Width : NotchMotion.SizeOf(face).Width;
        x = middle - width * scale / 2;
        return strength > 0;
    }

    GraphicsPath Shape(float width, float height)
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

    /* ---------- small helpers: places are in units at 100%, from the notch's own corner ---------- */

    RectangleF At(float left, float top, float width, float height)
    {
        return new RectangleF(x + left * scale, top * scale, width * scale, height * scale);
    }

    RectangleF At(RectangleF area) { return At(area.X, area.Y, area.Width, area.Height); }

    Color Ink(Color color) { return Color.FromArgb((int)(color.A * strength), color); }

    void Write(string words, Font font, Color color, RectangleF area, StringFormat format)
    {
        using (var ink = new SolidBrush(Ink(color))) g.DrawString(words, font, ink, area, format);
    }

    void Fill(RectangleF area, float round, Color color)
    {
        using (var shape = DockPainter.Rounded(area, round * scale))
        using (var ink = new SolidBrush(Ink(color))) g.FillPath(ink, shape);
    }

    void DrawCover(NotchTrack track, RectangleF area, float round)
    {
        if (track == null || track.Cover == null)
        {
            Fill(area, round, Color.FromArgb(30, 255, 255, 255));
            Write("\uE8D6", area.Width > 40 * scale ? bigGlyph : glyph, Quiet, area, Middle);
            return;
        }
        using (var look = new ImageAttributes())
        using (var shape = DockPainter.Rounded(area, round * scale))
        {
            look.SetColorMatrix(new ColorMatrix { Matrix33 = strength });
            var whole = new Rectangle(0, 0, track.Cover.Width, track.Cover.Height);
            using (var paint = new TextureBrush(track.Cover, whole, look))
            {
                paint.TranslateTransform(area.X, area.Y);
                paint.ScaleTransform(area.Width / whole.Width, area.Height / whole.Height);
                g.FillPath(paint, shape);
            }
        }
    }

    string Clock(DateTime when)
    {
        return when.ToString(TwentyFour ? "HH:mm" : "h:mm tt", English).ToLowerInvariant();
    }

    bool TwentyFour;

    static string Length(TimeSpan span)
    {
        return span.TotalHours >= 1 ? span.ToString(@"h\:mm\:ss") : span.ToString(@"m\:ss");
    }

    /* ---------- the closed notch ---------- */

    // The time stays in the same spot whether the notch is closed or open.
    void DrawTime(NotchMotion motion, NotchNews news)
    {
        TwentyFour = news.TwentyFour;
        strength = Math.Min(1, motion.Shown(NotchFace.Pill) + motion.Shown(NotchFace.Open));
        var area = new RectangleF(x, 0, motion.Width * scale, 32 * scale);
        if (strength > 0) Write(Clock(DateTime.Now), time, Color.White, area, Middle);
    }

    void DrawPill(float width, NotchNews news)
    {
        if (news.Track != null && news.Track.Playing)
        {
            DrawCover(news.Track, At(12, 7, 18, 18), 5);
            float share = (float)(news.Track.Position / Math.Max(1, news.Track.Length));
            if (news.Track.Length > 0) DrawRing(At(width - 28, 8, 16, 16), share);
        }
        if (!news.TimerRunning) return;
        float left = news.Track != null && news.Track.Playing ? width - 84 : width - 62;
        Write(Length(news.TimerEnd - DateTime.Now), text, Mint, At(left, 0, 52, 32), Middle);
    }

    void DrawRing(RectangleF area, float share)
    {
        using (var track = new Pen(Ink(Color.FromArgb(60, 255, 255, 255)), 2.5f * scale)) g.DrawEllipse(track, area);
        using (var done = new Pen(Ink(Mint), 2.5f * scale)) g.DrawArc(done, area, -90, Math.Max(1, 360 * share));
    }

    void DrawTrack(NotchTrack track)
    {
        if (track == null) return;
        DrawCover(track, At(14, 8, 28, 28), 7);
        bool artist = track.Artist.Length > 0;
        Write(track.Title, strong, Color.White, At(52, artist ? 3 : 0, 262, artist ? 22 : 44), Left);
        if (artist) Write(track.Artist, small, Quiet, At(52, 22, 262, 18), Left);
    }

    void DrawNotice(NotchNews news, bool full, NotchButton over)
    {
        if (news.Notices.Count == 0) return;
        var notice = news.Notices[news.Notices.Count - 1];
        if (!full)
        {
            Write("\uEA8F", glyph, Mint, At(12, 0, 24, 34), Middle);
            Write(notice.Title, strong, Color.White, At(40, 0, 246, 34), Left);
            return;
        }
        Fill(At(20, 20, 44, 44), 14, Color.FromArgb(40, Mint));
        Write("\uEA8F", bigGlyph, Mint, At(20, 20, 44, 44), Middle);
        var close = At(NotchButtons.Dismiss.Area);
        if (over == NotchButtons.Dismiss) Fill(close, 9, Color.FromArgb(28, 255, 255, 255));
        Write("\uE8BB", closeGlyph, Quiet, close, Middle);
        string note = notice.Note.Replace("\n", ", ");
        bool two = note.Length > 0;
        Write(notice.Title, strong, Color.White, At(78, two ? 18 : 20, 296, two ? 24 : 44), Left);
        if (two) Write(note, text, Quiet, At(78, 42, 296, 22), Left);
    }

    /* ---------- the open notch ---------- */

    void DrawOpen(NotchNews news, NotchButton over)
    {
        Write(DateTime.Now.ToString("dddd d MMMM", English), text, Quiet, At(24, 3, 220, 26), Left);
        DrawBattery();
        if (over != null && over.Part != NotchPart.Line)
            Fill(At(over.Area), over.Part == NotchPart.Plan ? 14 : 10, Color.FromArgb(20, 255, 255, 255));
        DrawMusic(news.Track);
        DrawTimer(news);
        DrawPlan(news);
    }

    void DrawBattery()
    {
        var power = System.Windows.Forms.SystemInformation.PowerStatus;
        if ((power.BatteryChargeStatus & System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) != 0) return;
        bool charging = power.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online;
        string level = Math.Round(power.BatteryLifePercent * 100) + "%";
        Write(charging ? level + ", plugged in" : level, text, Quiet, At(400, 3, 196, 26), Right);
    }

    void DrawMusic(NotchTrack track)
    {
        DrawCover(track, At(NotchButtons.Cover), 14);
        if (track == null)
        {
            Write("Nothing is playing", strong, Color.White, At(132, 76, 180, 22), Left);
            Write("Music and videos show here", small, Quiet, At(132, 98, 184, 20), Left);
            return;
        }
        Write(track.Title, strong, Color.White, At(132, 52, 180, 22), Left);
        Write(track.Artist, text, Quiet, At(132, 73, 180, 20), Left);
        var line = At(NotchButtons.Line);
        Fill(line, 2, Color.FromArgb(56, 255, 255, 255));
        if (track.Length > 0)
        {
            float done = line.Width * (float)(track.Position / track.Length), dot = 10 * scale;
            Fill(new RectangleF(line.X, line.Y, Math.Max(line.Height, done), line.Height), 2, Color.White);
            using (var ink = new SolidBrush(Ink(Color.White)))
                g.FillEllipse(ink, line.X + done - dot / 2, line.Y + line.Height / 2 - dot / 2, dot, dot);
        }
        if (track.HasPrevious) Write("\uF8AC", glyph, Color.White, At(154, 118, 40, 34), Middle);
        Write(track.Playing ? "\uF8AE" : "\uF5B0", bigGlyph, Color.White, At(200, 118, 40, 34), Middle);
        if (track.HasNext) Write("\uF8AD", glyph, Color.White, At(246, 118, 40, 34), Middle);
    }

    void DrawTimer(NotchNews news)
    {
        Write("Timer", text, Quiet, At(24, 164, 50, 30), Left);
        foreach (var button in NotchButtons.For(news))
        {
            if (button.Part != NotchPart.Timer && button.Part != NotchPart.StopTimer) continue;
            Fill(At(button.Area), 10, Color.FromArgb(24, 255, 255, 255));
            string words = button.Part == NotchPart.StopTimer ? "Stop" : button.Minutes + " min";
            Write(words, text, Color.White, At(button.Area), Middle);
        }
        if (!news.TimerRunning) return;
        string left = Length(news.TimerEnd - DateTime.Now) + " left";
        Write(left, strong, Mint, At(76, 164, 160, 30), Left);
    }

    void DrawPlan(NotchNews news)
    {
        var plan = news.Plan.FindAll(one => one.Until > DateTime.Now);
        if (plan.Count == 0)
        {
            Write("Nothing planned", strong, Color.White, At(350, 102, 236, 22), Middle);
            Write("Events and classes show here", small, Quiet, At(350, 124, 236, 20), Middle);
            return;
        }
        for (int i = 0; i < Math.Min(3, plan.Count); i++)
        {
            float top = 54 + i * 48;
            string soon = SoonOf(plan[i]);
            float room = soon.Length > 0 ? 74 : 0;
            Fill(At(346, top + 6, 3, 32), 1.5f, i == 0 ? Mint : Color.FromArgb(90, 255, 255, 255));
            Write(plan[i].Title, strong, Color.White, At(358, top + 1, 232 - room, 22), Left);
            if (room > 0) Write(soon, small, Mint, At(516, top + 1, 74, 22), Right);
            Write(DayOf(plan[i]) + plan[i].Note, small, Quiet, At(358, top + 22, 232, 20), Left);
        }
    }

    static string SoonOf(NotchPlan one)
    {
        if (one.AllDay) return "";
        double minutes = Math.Ceiling((one.Start - DateTime.Now).TotalMinutes);
        return minutes <= 0 ? "Now" : minutes <= 90 ? "in " + minutes + " min" : "";
    }

    static string DayOf(NotchPlan one)
    {
        int days = (one.Start.Date - DateTime.Today).Days;
        if (days <= 0) return "";
        return (days == 1 ? "Tomorrow" : one.Start.ToString("ddd d MMM", English)) + (one.Note.Length > 0 ? ", " : "");
    }
}
