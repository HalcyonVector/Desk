// The chosen window's picture growing from the switcher into the window's own place, over a picture of the window you leave.
using System;
using System.Drawing;
using System.Windows.Forms;

class FlyingPicture : Form
{
    const float Flight = .18f, Fade = .06f; // seconds

    readonly FrameClock clock;
    LivePicture old, picture;
    Rectangle from, to;
    float time;

    public FlyingPicture()
    {
        Text = "Desk window switcher picture";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Color.Black;
        var handle = Handle; // the picture belongs to it
        clock = new FrameClock(this, Frame);
    }

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get
        {
            var setup = base.CreateParams;
            // No activation, not in Alt+Tab, on top, and clicks go through it.
            setup.ExStyle |= 0x08000000 | Native.WS_EX_TOOLWINDOW | 0x8 | Native.WS_EX_TRANSPARENT;
            return setup;
        }
    }

    public void Fly(IntPtr window, Rectangle start, Rectangle end, IntPtr leaving, Rectangle area)
    {
        Land();
        old = new LivePicture(Handle, leaving);
        picture = new LivePicture(Handle, window);
        if (!picture.Usable || !old.Usable)
        {
            Land();
            return;
        }
        Bounds = area;
        old.Place(new Rectangle(Point.Empty, Size));
        from = RectangleToClient(start);
        to = RectangleToClient(end);
        time = 0;
        Opacity = 1;
        Advance(0);
        Show();
        clock.Start();
    }

    void Advance(float share) { picture.Place(Between(from, to, share)); }

    void Frame(float seconds)
    {
        time += seconds;
        Advance(Ease(Math.Min(1, time / Flight)));
        if (time > Flight) Opacity = Math.Max(0, 1 - (time - Flight) / Fade);
        if (time >= Flight + Fade) Land();
    }

    void Land()
    {
        clock.Stop();
        Hide();
        if (picture != null) picture.Dispose();
        if (old != null) old.Dispose();
        picture = old = null;
    }

    public static float Ease(float share)
    {
        float left = 1 - share;
        return 1 - left * left * left;
    }

    public static Rectangle Between(Rectangle a, Rectangle b, float share)
    {
        Func<int, int, int> mix = (one, other) => (int)Math.Round(one + (other - one) * share);
        return Rectangle.FromLTRB(mix(a.Left, b.Left), mix(a.Top, b.Top), mix(a.Right, b.Right), mix(a.Bottom, b.Bottom));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Land();
            clock.Dispose();
        }
        base.Dispose(disposing);
    }
}
