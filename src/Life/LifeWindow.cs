// A clear window over the page, still inside the desktop, where rain, snow, fog and lights move.
// Windows' own compositor draws them on the graphics card. Desk only turns the clock they all follow, a few times a second,
// because left alone the compositor would redraw them as often as the screen can show, and use up the battery.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;

class LifeWindow : Form
{
    const int LayeredClickThroughUndrawn = 0x80000 | 0x20 | 0x200000 | 0x8000000 | 0x80;
    const int Corner = 26; // roundness of the places left out, close to that of the widgets
    static IntPtr queue; // the compositor needs one on this thread, once

    readonly Timer turning = new Timer();
    readonly Stopwatch time = new Stopwatch();
    LifeScenes scenes;
    Compositor compositor;
    DesktopWindowTarget target;

    public LifeWindow()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        turning.Tick += delegate { scenes.TurnTo(time.Elapsed.TotalSeconds); };
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override CreateParams CreateParams
    {
        get
        {
            var made = base.CreateParams;
            made.ExStyle |= LayeredClickThroughUndrawn;
            return made;
        }
    }

    // Puts it in the desktop, just above the page.
    public void Join(IntPtr desktop)
    {
        Native.SetWindowLongPtr(Handle, -16, new IntPtr(0x44000000)); // a child that leaves its neighbours alone
        Native.SetLayeredWindowAttributes(Handle, 0, 255, 2); // without this a click-through window is never drawn
        Native.SetParent(Handle, desktop);
        if (queue == IntPtr.Zero)
        {
            var options = new QueueOptions { Size = 12, Thread = 2 };
            Marshal.ThrowExceptionForHR(CreateDispatcherQueueController(options, out queue));
        }
        compositor = new Compositor();
        object made;
        Marshal.ThrowExceptionForHR(((IDesktopInterop)(object)compositor).CreateDesktopWindowTarget(Handle, true, out made));
        target = (DesktopWindowTarget)made;
    }

    public void PlaceAt(Point place, Size size)
    {
        Native.SetWindowPos(Handle, IntPtr.Zero, place.X, place.Y, size.Width, size.Height, 0x10);
    }

    public void Play(IEnumerable<Dictionary<string, object>> effects, Size size)
    {
        var stage = compositor.CreateContainerVisual();
        scenes = new LifeScenes(compositor, stage, size);
        foreach (var effect in effects) scenes.Add(effect);
        turning.Interval = 1000 / Math.Max(1, scenes.FramesPerSecond);
        var old = target.Root;
        target.Root = stage;
        if (old != null) old.Dispose();
        var appear = compositor.CreateScalarKeyFrameAnimation();
        appear.InsertKeyFrame(0, 0);
        appear.InsertKeyFrame(1, 1);
        appear.Duration = TimeSpan.FromSeconds(1.2);
        stage.StartAnimation("Opacity", appear);
    }

    // Rain falls behind the widgets: their places are cut out of this window.
    public void LeaveOut(IEnumerable<Rectangle> places)
    {
        IntPtr region = CreateRectRgn(0, 0, Width, Height);
        foreach (var place in places)
        {
            IntPtr hole = CreateRoundRectRgn(place.Left, place.Top, place.Right + 1, place.Bottom + 1, Corner, Corner);
            CombineRgn(region, region, hole, 4); // the first without the second
            DeleteObject(hole);
        }
        SetWindowRgn(Handle, region, false); // Windows owns the region from here on
    }

    // Out of sight, the clock stands still.
    public void ShowIt(bool shown)
    {
        Native.ShowWindow(Handle, shown ? 4 : 0);
        turning.Enabled = shown;
        if (shown) time.Start();
        else time.Stop();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) turning.Dispose();
        if (disposing && target != null) target.Dispose();
        if (disposing && compositor != null) compositor.Dispose();
        target = null;
        compositor = null;
        base.Dispose(disposing);
    }

    /* ---------- Windows ---------- */

    [StructLayout(LayoutKind.Sequential)]
    struct QueueOptions { public int Size, Thread, Apartment; }

    [ComImport, Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDesktopInterop
    {
        [PreserveSig]
        int CreateDesktopWindowTarget(IntPtr window, bool topmost, [MarshalAs(UnmanagedType.IInspectable)] out object target);
    }

    [DllImport("CoreMessaging.dll")]
    static extern int CreateDispatcherQueueController(QueueOptions options, out IntPtr controller);
    [DllImport("gdi32.dll")]
    static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);
    [DllImport("gdi32.dll")]
    static extern IntPtr CreateRoundRectRgn(int left, int top, int right, int bottom, int wide, int high);
    [DllImport("gdi32.dll")]
    static extern int CombineRgn(IntPtr result, IntPtr one, IntPtr other, int how);
    [DllImport("gdi32.dll")]
    static extern bool DeleteObject(IntPtr thing);
    [DllImport("user32.dll")]
    static extern int SetWindowRgn(IntPtr window, IntPtr region, bool redraw);
}
