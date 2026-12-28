// Small live pictures of an app's open windows, above its icon on the dock. Windows draws the pictures itself.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class PreviewWindow : Form
{
    const float ComeIn = .14f, GoAway = .1f; // seconds
    const int Edge = 8, TitleHeight = 32, PictureHeight = 124, Narrowest = 132, Widest = 224, CloseSize = 28; // at 100%

    class Card
    {
        public IntPtr Window, Picture;
        public string Title;
        public Rectangle Area, Frame; // the whole card, and the space for its picture
    }

    readonly List<Card> cards = new List<Card>();
    readonly FrameClock clock;
    Font title, sign;
    float scale = 1, shown, aim;
    Card over;
    bool overClose;

    public Action<IntPtr> Chosen = delegate { };

    public PreviewWindow()
    {
        Text = "Desk window previews";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        Opacity = 0;
        var handle = Handle; // the pictures belong to it
        clock = new FrameClock(this, Frame);
    }

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get
        {
            var setup = base.CreateParams;
            setup.ExStyle |= 0x08000000 | Native.WS_EX_TOOLWINDOW | 0x8; // no activation, not in Alt+Tab, on top
            return setup;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int round = 2, rim = 0x4A4A4A;
        DwmSetWindowAttribute(Handle, 33, ref round, 4);
        DwmSetWindowAttribute(Handle, 34, ref rim, 4);
    }

    int Px(float value) { return (int)Math.Round(value * scale); }

    // Whether this many windows are sure to fit side by side.
    public static bool Fits(int windows, float scale, int screenWidth)
    {
        return windows * (Widest + 2 * Edge) * scale + 2 * Edge * scale < screenWidth;
    }

    /* ---------- showing ---------- */

    // middle: where the app's icon is on the screen. bar: the dock.
    public void ShowFor(List<AppWindow> windows, int middle, Rectangle bar, float displayScale, Color glass)
    {
        SetScale(displayScale);
        BackColor = glass;
        Clear();
        int left = Px(Edge), height = Px(Edge * 3 + TitleHeight + PictureHeight);
        foreach (var window in windows)
        {
            var card = Make(window.Handle, left);
            cards.Add(card);
            left = card.Area.Right;
        }
        var screen = Screen.PrimaryScreen.Bounds;
        int width = left + Px(Edge), gap = PanelWindow.GapAbove(scale);
        int x = Math.Max(screen.Left + gap, Math.Min(screen.Right - gap - width, middle - width / 2));
        Bounds = new Rectangle(x, bar.Top - gap - height, width, height);
        PointAt(PointToClient(Cursor.Position));
        Invalidate();
        if (!Visible) Show();
        Fade(1);
    }

    void SetScale(float wanted)
    {
        if (title != null && wanted == scale) return;
        scale = wanted;
        if (title != null) title.Dispose();
        if (sign != null) sign.Dispose();
        title = new Font("Segoe UI", 12.5f * scale, GraphicsUnit.Pixel);
        sign = new Font("Segoe Fluent Icons", 10 * scale, GraphicsUnit.Pixel);
        if (sign.Name != "Segoe Fluent Icons") sign = new Font("Segoe MDL2 Assets", 10 * scale, GraphicsUnit.Pixel); // Windows 10
    }

    // The picture keeps the window's shape, in a card that is never too narrow to read its title.
    Card Make(IntPtr window, int left)
    {
        var card = new Card { Window = window, Title = AppWindows.TitleOf(window) };
        var size = new Native.SIZE();
        if (DwmRegisterThumbnail(Handle, window, out card.Picture) == 0) DwmQueryThumbnailSourceSize(card.Picture, out size);
        else card.Picture = IntPtr.Zero;
        bool usable = size.cx > 0 && size.cy > 0;
        float shrink = usable ? Math.Min((float)Px(Widest) / size.cx, (float)Px(PictureHeight) / size.cy) : 0;
        shrink = Math.Min(shrink, 1);
        int width = Math.Max(Px(Narrowest), (int)(size.cx * shrink));
        int edge = Px(Edge);
        card.Area = new Rectangle(left, edge, width + 2 * edge, Px(Edge + TitleHeight + PictureHeight));
        card.Frame = new Rectangle(left + edge, edge + Px(TitleHeight), width, Px(PictureHeight));
        if (!usable) return card;
        int pictureWidth = (int)(size.cx * shrink), pictureHeight = (int)(size.cy * shrink);
        int x = card.Frame.X + (width - pictureWidth) / 2, y = card.Frame.Y + (card.Frame.Height - pictureHeight) / 2;
        var place = new Placing
        {
            What = 0x1 | 0x4 | 0x8, // where, how solid, and that it shows
            To = new Native.RECT { L = x, T = y, R = x + pictureWidth, B = y + pictureHeight },
            Opacity = 255,
            Visible = true,
        };
        DwmUpdateThumbnailProperties(card.Picture, ref place);
        return card;
    }

    void Clear()
    {
        foreach (var card in cards)
            if (card.Picture != IntPtr.Zero) DwmUnregisterThumbnail(card.Picture);
        cards.Clear();
        over = null;
    }

    public void FadeOut() { Fade(0); }

    void Fade(float to)
    {
        aim = to;
        if (!DockStage.AnimationsOn()) shown = to;
        clock.Start();
    }

    void Frame(float seconds)
    {
        shown = aim > shown ? Math.Min(aim, shown + seconds / ComeIn) : Math.Max(aim, shown - seconds / GoAway);
        Opacity = shown;
        if (shown != aim) return;
        clock.Stop();
        if (aim > 0) return;
        Hide();
        Clear(); // Windows stops drawing the pictures
    }

    /* ---------- drawing ---------- */

    Rectangle CloseButton(Card card)
    {
        int size = Px(CloseSize);
        return new Rectangle(card.Area.Right - size - Px(4), card.Area.Y + Px(4), size, size);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        const TextFormatFlags Line = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
        foreach (var card in cards)
        {
            if (card == over) Fill(g, card.Area, Color.FromArgb(34, 255, 255, 255));
            var close = CloseButton(card);
            int right = card == over ? close.Left : card.Frame.Right;
            var text = Rectangle.FromLTRB(card.Frame.X, card.Area.Y, right, card.Frame.Y);
            TextRenderer.DrawText(g, card.Title, title, text, Color.White, Line | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            if (card != over) continue;
            if (overClose) Fill(g, close, Color.FromArgb(196, 43, 28)); // the red of Windows' own close buttons
            TextRenderer.DrawText(g, "\uE8BB", sign, close, Color.White, Line | TextFormatFlags.HorizontalCenter);
        }
    }

    void Fill(Graphics g, Rectangle area, Color color)
    {
        using (var shape = DockPainter.Rounded(area, 6 * scale))
        using (var brush = new SolidBrush(color)) g.FillPath(brush, shape);
    }

    /* ---------- the pointer ---------- */

    void PointAt(Point at)
    {
        var now = cards.Find(card => card.Area.Contains(at));
        bool close = now != null && CloseButton(now).Contains(at);
        if (now == over && close == overClose) return;
        over = now;
        overClose = close;
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e) { PointAt(e.Location); }
    protected override void OnMouseLeave(EventArgs e) { PointAt(new Point(-1, -1)); }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        PointAt(e.Location);
        if (over == null) return;
        if (e.Button == MouseButtons.Middle || e.Button == MouseButtons.Left && overClose) AppWindows.Close(over.Window);
        else if (e.Button == MouseButtons.Left) Chosen(over.Window);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x21) // clicked: don't come to the front
        {
            m.Result = (IntPtr)3;
            return;
        }
        base.WndProc(ref m);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Clear();
            clock.Dispose();
            if (title != null) title.Dispose();
            if (sign != null) sign.Dispose();
        }
        base.Dispose(disposing);
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct Placing
    {
        public int What;
        public Native.RECT To, From;
        public byte Opacity;
        [MarshalAs(UnmanagedType.Bool)] public bool Visible;
        [MarshalAs(UnmanagedType.Bool)] public bool InsideOnly;
    }

    [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(IntPtr on, IntPtr of, out IntPtr picture);
    [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(IntPtr picture);
    [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(IntPtr picture, out Native.SIZE size);
    [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(IntPtr picture, ref Placing how);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int what, ref int value, int size);
}
