// How the switcher looks and moves: the strip, the pictures spreading out from their windows, and the sliding mark.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class SwitcherWindow
{
    const int StripPicture = 170, GridPicture = 330; // the tallest a picture gets, at 100%
    const int Around = 12, Header = 78, TitleHeight = 34, NameHeight = 44, CloseSize = 26, Growth = 9; // at 100%
    const int OneRow = 6; // windows
    const float ComeIn = .1f, GoAway = .12f, Spread = .26f; // seconds
    const float Dimming = .3f; // of the windows that aren't chosen
    const float Slide = 22; // how fast the mark follows, per second
    const TextFormatFlags Line = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix
        | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;

    Font title, name, large;
    Bitmap backdrop; // the darkened wallpaper behind the grid
    Color glass = Color.FromArgb(28, 34, 38);
    float scale = 1, shown, moved = 1; // moved: how far the pictures are on their way
    bool entering; // the pictures are still coming from their windows
    RectangleF mark;
    Point pointerWas;
    bool overClose;
    int openedAt;

    public Func<float> DisplayScale = delegate { return 1; };
    public Func<Color> Glass = delegate { return Color.FromArgb(28, 34, 38); };
    public Func<Image> Wallpaper = delegate { return null; };

    int Px(float value) { return (int)Math.Round(value * scale); }

    void DisposeLook()
    {
        foreach (var thing in new IDisposable[] { title, name, large, backdrop }) if (thing != null) thing.Dispose();
        title = name = large = null;
        backdrop = null;
    }

    void TakeLook()
    {
        glass = Glass();
        BackColor = glass;
        if (title != null && scale == DisplayScale()) return;
        DisposeLook();
        scale = DisplayScale();
        title = new Font("Segoe UI", 13 * scale, GraphicsUnit.Pixel);
        large = new Font("Segoe UI Variable Display", 22 * scale, GraphicsUnit.Pixel);
        name = new Font("Segoe UI Semibold", 15 * scale, GraphicsUnit.Pixel);
    }

    /* ---------- opening ---------- */

    void TakePictures()
    {
        // Windows draws later pictures over earlier ones, so the window in front comes last.
        for (int i = all.Count - 1; i >= 0; i--) all[i].Picture = new LivePicture(Handle, all[i].Window);
    }

    void ShowStrip()
    {
        reveal.Stop();
        if (state != State.Waiting) return;
        state = State.Strip;
        TakeLook();
        Shape(true);
        TakePictures();
        ArrangeStrip();
        moved = 1;
        entering = false;
        Open();
    }

    void ArrangeStrip()
    {
        var screen = Screen.PrimaryScreen.Bounds;
        int edge = Px(Around);
        // A few windows stay in one row, with smaller pictures if needed. More of them take several rows.
        int tall = cards.Count <= OneRow ? Px(StripPicture + 60) : screen.Height * 74 / 100;
        var size = SwitchLayout.Arrange(cards, new Size(screen.Width * 86 / 100, tall), scale, StripPicture, Px(14));
        foreach (var card in cards) Shift(card, edge, edge);
        int width = size.Width + 2 * edge, height = size.Height + edge + Px(NameHeight);
        Bounds = new Rectangle(screen.X + (screen.Width - width) / 2, screen.Y + (screen.Height - height) / 2, width, height);
        foreach (var card in cards) card.From = card.Now = card.Frame;
        TakeBackdrop(118);
    }

    void ShowGrid()
    {
        Gather();
        state = State.Grid;
        TakeLook();
        Shape(false);
        var screen = Bounds = Screen.PrimaryScreen.Bounds;
        TakeBackdrop(178);
        TakePictures();
        // The one before this, as with Alt+Tab, so Enter goes back to it.
        int next = chosen == null ? 0 : 1;
        chosen = cards.ElementAtOrDefault(Math.Min(next, cards.Count - 1));
        ArrangeGrid();
        foreach (var card in cards) card.From = card.Now = PlaceOnScreen(card, screen);
        moved = DockStage.AnimationsOn() ? 0 : 1;
        entering = true;
        openedAt = Environment.TickCount;
        Open();
        AppWindows.ComeForward(Handle);
        watch.Start();
    }

    void ArrangeGrid()
    {
        if (cards.Count == 0) return;
        int side = Width / 24, top = Px(Header), bottom = Px(40);
        var room = new Size(Width - 2 * side, Height - top - bottom);
        var size = SwitchLayout.Arrange(cards, room, scale, GridPicture, Px(TitleHeight));
        foreach (var card in cards) Shift(card, (Width - size.Width) / 2, top + (room.Height - size.Height) / 2);
    }

    static void Shift(SwitchCard card, int x, int y)
    {
        card.Cell.Offset(x, y);
        card.Frame.Offset(x, y);
    }

    // Where the window itself is. A minimized one has no place, so it grows a little where its picture goes.
    static Rectangle PlaceOnScreen(SwitchCard card, Rectangle screen)
    {
        if (card.Minimized) return Rectangle.Inflate(card.Frame, -card.Frame.Width / 10, -card.Frame.Height / 10);
        var place = AppWindows.Bounds(card.Window);
        place.Offset(-screen.X, -screen.Y);
        return place;
    }

    void Open()
    {
        pointerWas = Cursor.Position;
        overClose = false;
        mark = chosen == null ? RectangleF.Empty : chosen.Cell;
        shown = DockStage.AnimationsOn() ? 0 : 1;
        Opacity = shown;
        foreach (var card in cards) card.Lift = card == chosen ? 1 : 0;
        PlacePictures();
        Invalidate();
        Show();
        BringToFront(); // over the dock and the notch
        DrawIcons();
        clock.Start();
    }

    // The cards have new places: the pictures move there from where they are.
    void Glide()
    {
        foreach (var card in all) card.From = card.Now;
        entering = false;
        moved = DockStage.AnimationsOn() ? 0 : 1;
        Invalidate();
        clock.Start();
    }

    // The pictures return to their windows while the real ones come back behind them.
    void SpreadBack(SwitchCard next)
    {
        if (next != null && next.Picture != null)
        {
            next.Picture.Dispose();
            next.Picture = new LivePicture(Handle, next.Window); // now drawn over the others
        }
        foreach (var card in cards)
        {
            card.From = card.Now;
            card.Frame = PlaceOnScreen(card, Bounds);
        }
        moved = DockStage.AnimationsOn() ? 0 : 1;
        Invalidate(); // without titles
        clock.Start();
    }

    /* ---------- movement ---------- */

    void Frame(float seconds)
    {
        bool still = !DockStage.AnimationsOn();
        bool leaving = state == State.Leaving;
        if (moved < 1)
        {
            float was = moved;
            moved = Math.Min(1, moved + seconds / Spread);
            if (was < .6f && moved >= .6f) Invalidate(); // the titles come in once the pictures are nearly there
        }
        // From the grid, the pictures reach their windows first and then give way to them.
        bool fades = leaving && moved > .75f;
        if (fades) shown = Math.Max(0, shown - seconds / GoAway);
        else if (!leaving) shown = Math.Min(1, shown + seconds / ComeIn);
        if (still) shown = leaving ? 0 : 1;
        Opacity = shown;
        float follow = still ? 1 : Math.Min(1, seconds * Slide);
        bool marked = MoveMark(follow) & Lift(follow);
        PlacePictures();
        DrawIcons();
        if (leaving && shown <= 0) Finish();
        else if (!leaving && marked && moved >= 1 && shown >= 1) clock.Stop();
    }

    // How far the pictures look like cards, and not yet or no longer like the windows themselves.
    float Settled { get { return state == State.Leaving && IsGrid ? 1 - moved : entering ? moved : 1; } }
    bool IsGrid { get { return Size == Screen.PrimaryScreen.Bounds.Size; } }

    void PlacePictures()
    {
        float share = FlyingPicture.Ease(moved), settled = Settled;
        foreach (var card in all)
        {
            if (card.Picture == null) continue;
            bool matches = cards.Contains(card);
            if (matches) card.Now = FlyingPicture.Between(card.From, card.Frame, share);
            float lift = card.Lift * settled;
            int wider = Px(Growth * lift), taller = card.Now.Width == 0 ? 0 : wider * card.Now.Height / card.Now.Width;
            card.Drawn = Rectangle.Inflate(card.Now, wider, taller);
            card.Picture.Place(card.Drawn, matches ? 1 - Dimming * settled * (1 - card.Lift) : 0);
        }
    }

    // Gives true once the chosen picture is at its largest and the others are back to normal.
    bool Lift(float share)
    {
        bool done = true;
        foreach (var card in cards)
        {
            float to = card == chosen ? 1 : 0;
            card.Lift += (to - card.Lift) * share;
            if (Math.Abs(to - card.Lift) < .01f) card.Lift = to;
            else done = false;
        }
        return done;
    }

    void DrawIcons()
    {
        if (state == State.Closed || !Visible) return;
        icons.Draw(cards, Bounds, scale, glass, chosen == null ? Rectangle.Empty : CloseButton(chosen), overClose, shown * Settled);
    }

    // The window you leave stands in for itself while the chosen picture grows over it, so the real one, which is
    // already in front and takes what you type, isn't seen twice. That only works if it covers the place of the other.
    void Fly(SwitchCard card)
    {
        Rectangle from = AppWindows.Bounds(before), to = AppWindows.Bounds(card.Window);
        if (!AppWindows.IsOpen(before) || !from.Contains(to)) return;
        flying.Fly(card.Window, RectangleToScreen(card.Drawn), to, before, from);
        BringToFront(); // the strip fades above it
        card.Picture.Dispose();
    }

    // Gives true once the mark is around the chosen window.
    bool MoveMark(float share)
    {
        if (chosen == null || state == State.Leaving) return true;
        RectangleF to = chosen.Cell, was = mark;
        if (was == to) return true;
        mark = new RectangleF(was.X + (to.X - was.X) * share, was.Y + (to.Y - was.Y) * share,
            was.Width + (to.Width - was.Width) * share, was.Height + (to.Height - was.Height) * share);
        if (Math.Abs(mark.X - to.X) + Math.Abs(mark.Y - to.Y) + Math.Abs(mark.Width - to.Width) < 1) mark = to;
        Invalidate(Rectangle.Inflate(Rectangle.Round(was), 3, 3));
        Invalidate(Rectangle.Inflate(Rectangle.Round(mark), 3, 3));
        return false;
    }

    /* ---------- drawing ---------- */

    void Shape(bool strip)
    {
        int round = strip ? 2 : 1, rim = strip ? 0x4A4A4A : unchecked((int)0xFFFFFFFE); // the grid has neither
        DwmSetWindowAttribute(Handle, 33, ref round, 4);
        DwmSetWindowAttribute(Handle, 34, ref rim, 4);
    }

    // The wallpaper behind this window, blurred. shade: how dark it gets, from 0 to 255.
    void TakeBackdrop(int shade)
    {
        if (backdrop != null) backdrop.Dispose();
        var screen = Screen.PrimaryScreen.Bounds;
        backdrop = new Bitmap(Width, Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(backdrop))
        using (var dark = new SolidBrush(Color.FromArgb(shade, glass)))
        {
            g.Clear(glass);
            var wallpaper = Wallpaper();
            // Drawn small and then large, which blurs it, so it stays behind the windows.
            if (wallpaper != null)
                using (var small = new Bitmap(wallpaper, screen.Width / 24, screen.Height / 24))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(small, new Rectangle(screen.X - Left - 24, screen.Y - Top - 24, screen.Width + 48, screen.Height + 48));
                }
            g.FillRectangle(dark, ClientRectangle);
        }
    }

    // Under the strip's pictures, for the whole title of the chosen window.
    Rectangle NameLine { get { return new Rectangle(0, Height - Px(NameHeight), Width, Px(NameHeight - 6)); } }

    Rectangle DesktopsButton
    {
        get { return new Rectangle(Width - Px(24 + 150), Px(26), Px(150), Px(34)); }
    }

    Rectangle CloseButton(SwitchCard card)
    {
        int size = Px(CloseSize);
        return new Rectangle(card.Drawn.Right - size - Px(6), card.Drawn.Y + Px(6), size, size);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        bool grid = IsGrid;
        if (backdrop != null) g.DrawImageUnscaled(backdrop, 0, 0);
        if (state == State.Leaving && grid || grid && moved < .6f) return; // only the pictures move
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (grid) DrawHeader(g);
        else if (chosen != null)
            TextRenderer.DrawText(g, chosen.Title, name, Rectangle.Inflate(NameLine, -Px(24), 0), Color.White, Line | TextFormatFlags.HorizontalCenter);
        if (chosen != null)
            using (var shape = DockPainter.Rounded(mark, 9 * scale))
            using (var fill = new SolidBrush(Color.FromArgb(46, 255, 255, 255)))
            using (var rim = new Pen(Color.FromArgb(200, 255, 255, 255), 1.5f * scale))
            {
                g.FillPath(fill, shape);
                g.DrawPath(rim, shape);
            }
        foreach (var card in cards) if (e.ClipRectangle.IntersectsWith(card.Cell)) DrawCard(g, card, grid);
    }

    void DrawHeader(Graphics g)
    {
        string text = search.Length > 0 ? search : all.Count == 0 ? "No windows are open" : "Type to find a window";
        if (search.Length > 0 && cards.Count == 0) text = "No window is called \u201C" + search + "\u201D";
        var quiet = Color.FromArgb(200, 206, 210);
        var middle = new Rectangle(Width / 4, Px(20), Width / 2, Px(46));
        TextRenderer.DrawText(g, text, large, middle, search.Length > 0 ? Color.White : quiet, Line | TextFormatFlags.HorizontalCenter);
        using (var shape = DockPainter.Rounded(DesktopsButton, 8 * scale))
        using (var fill = new SolidBrush(Color.FromArgb(30, 255, 255, 255))) g.FillPath(fill, shape);
        TextRenderer.DrawText(g, "Virtual desktops", title, DesktopsButton, Color.White, Line | TextFormatFlags.HorizontalCenter);
    }

    void DrawCard(Graphics g, SwitchCard card, bool titled)
    {
        if (!card.Picture.Usable) // nothing to show of it, so only its icon stands there
            using (var shape = DockPainter.Rounded(card.Frame, 6 * scale))
            using (var fill = new SolidBrush(Color.FromArgb(26, 255, 255, 255))) g.FillPath(fill, shape);
        if (!titled) return;
        var place = new Rectangle(card.Cell.X + Px(14), card.Cell.Y, card.Cell.Width - 2 * Px(14), Px(TitleHeight - 4));
        var color = card == chosen ? Color.White : Color.FromArgb(205, 211, 215);
        TextRenderer.DrawText(g, card.Title, title, place, color, Line | TextFormatFlags.HorizontalCenter);
    }

    void PointAt(Point at)
    {
        var card = cards.Find(one => one.Cell.Contains(at));
        bool close = card != null && CloseButton(card).Contains(at);
        if (card != null) ChooseCard(card);
        if (close == overClose) return;
        overClose = close;
        DrawIcons();
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int what, ref int value, int size);
}
