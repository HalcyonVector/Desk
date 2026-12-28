// Puts the dock's picture on the screen: when to draw it again, where it stands, and sliding in and out.
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class DockStage : IDisposable
{
    const float ComeIn = .3f, GoAway = .2f; // seconds

    readonly LayeredSurface surface;
    readonly FrameClock clock;
    readonly DockMotion motion = new DockMotion();
    DockPainter painter;
    DockLayout layout;
    bool shown = true, stale, slim;
    float cut, slideFrom, slideTime = 1; // cut: pixels of the dock below the screen's edge

    public readonly DockPointer Pointer = new DockPointer();
    public readonly DockStatus Status = new DockStatus();
    public bool TwentyFour;

    public DockStage(Control window)
    {
        surface = new LayeredSurface(window.Handle);
        clock = new FrameClock(window, Frame);
    }

    public DockLayout Layout { get { return layout; } }
    public float Scale { get; private set; }
    public bool Shown { get { return shown; } }

    static Rectangle Screen { get { return System.Windows.Forms.Screen.PrimaryScreen.Bounds; } }
    int BarLeft { get { return Screen.X + (Screen.Width - layout.Bar.Width) / 2; } }

    // Where the bar stands when it is not hidden.
    public Rectangle Bar
    {
        get { return new Rectangle(BarLeft, Screen.Bottom - layout.Height + layout.Bar.Y, layout.Bar.Width, layout.Bar.Height); }
    }

    public Point ToLayout(Point screen)
    {
        float y = screen.Y - (Screen.Bottom - layout.Height) - cut;
        var bar = layout.BarWhen(slim ? 1 : 0);
        y = layout.Bar.Y + (y - bar.Y) * layout.Bar.Height / bar.Height; // the same spot on the usual dock
        return new Point(screen.X - BarLeft, (int)Math.Floor(y));
    }

    public void ScreenChanged()
    {
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) Scale = g.DpiX / 96f;
        if (painter != null) painter.Dispose();
        painter = new DockPainter(Scale);
    }

    public void TakeColour(Image wallpaper)
    {
        painter.TakeColour(wallpaper);
        if (layout != null) Refresh();
    }

    public void Arrange(DockApps apps)
    {
        layout = new DockLayout(apps, Scale, Screen.Width, painter.ClockWidth());
    }

    // Something looks different: draw it, and keep drawing until everything has moved into place.
    public void Refresh()
    {
        motion.Aim(layout, Pointer, Status.Active, slim);
        stale = true;
        if (!AnimationsOn()) motion.Finish();
        clock.Start();
    }

    public void MakeSlim(bool value)
    {
        if (slim == value) return;
        slim = value;
        Refresh();
    }

    public void Jump(DockSlot slot)
    {
        if (AnimationsOn()) motion.Jump(slot);
        clock.Start();
    }

    public void Slide(bool show)
    {
        shown = show;
        slideFrom = cut;
        slideTime = AnimationsOn() ? 0 : 1;
        clock.Start();
    }

    void Frame(float seconds)
    {
        bool sliding = StepSlide(seconds);
        bool hidden = !shown && !sliding;
        if (hidden) motion.Finish(); // nobody sees it move
        bool moving = motion.Step(seconds);
        if ((moving || stale) && !hidden)
        {
            Draw();
            stale = false;
        }
        surface.Show(Screen, (int)Math.Round(cut));
        if (!moving && !sliding) clock.Stop();
    }

    bool StepSlide(float seconds)
    {
        float aim = shown ? 0 : layout.Height;
        if (cut == aim) return false;
        slideTime = Math.Min(1, slideTime + seconds / (shown ? ComeIn : GoAway));
        // Comes in quickly and settles softly. Going away, it picks up speed.
        float left = 1 - slideTime;
        float share = shown ? 1 - left * left * left * left : slideTime * slideTime * (2 - slideTime);
        cut = slideTime >= 1 ? aim : slideFrom + (aim - slideFrom) * share;
        return true;
    }

    void Draw()
    {
        // An even width keeps the middle on a whole pixel. The bar may still be shrinking to its new size.
        int width = 2 * (int)Math.Ceiling(Math.Max(motion.BarWidth, layout.Bar.Width) / 2);
        painter.Draw(surface.Canvas(new Size(width, layout.Height)), width / 2, layout, motion, Status, TwentyFour);
    }

    static bool AnimationsOn()
    {
        bool on;
        return SystemInformation.UIEffectsEnabled && (!SystemParametersInfo(0x1042, 0, out on, 0) || on);
    }

    public void Dispose()
    {
        clock.Dispose();
        surface.Dispose();
        painter.Dispose();
    }

    [DllImport("user32.dll")] static extern bool SystemParametersInfo(int what, int a, out bool value, int save);
}
