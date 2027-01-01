// Brings an app to the front once it has opened. Windows only lets the program in use do that, and by the time an app
// has a window that is often the one you came from, so the new window would stay hidden behind it.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class Arrivals : IDisposable
{
    // All in milliseconds.
    const int Looks = 40;
    const int Patience = 15000; // a big program can take this long to show a window
    const int Settling = 800; // the window you came from may still take the front back
    const int Calling = 3000; // an app that is already open answers sooner than this

    readonly Timer timer = new Timer { Interval = Looks };
    HashSet<IntPtr> known = new HashSet<IntPtr>();
    IntPtr arrived;
    int askedAt, arrivedAt;

    public Arrivals() { timer.Tick += delegate { Look(); }; }

    public void Dispose() { timer.Dispose(); }

    // Something is about to be opened.
    public void Expect()
    {
        AllowSetForegroundWindow(AnyProgram);
        AppWindows.LowerStuck(IntPtr.Zero);
        known = new HashSet<IntPtr>(AppWindows.OnTaskbar());
        arrived = IntPtr.Zero;
        askedAt = Environment.TickCount;
        timer.Start();
    }

    // An app that was open already, and wasn't allowed to come forward, flashes instead.
    public void Called(IntPtr window)
    {
        if (timer.Enabled && arrived == IntPtr.Zero && Environment.TickCount - askedAt < Calling) Bring(window);
    }

    void Look()
    {
        // You have gone on to something else, so nothing may jump in front of it.
        bool clicked = GetAsyncKeyState(1) < 0 || GetAsyncKeyState(2) < 0;
        int now = Environment.TickCount;
        if (clicked || now - askedAt > Patience || arrived != IntPtr.Zero && now - arrivedAt > Settling)
        {
            timer.Stop();
            return;
        }
        // A second window can follow at once, such as the program after its loading screen.
        var fresh = AppWindows.OnTaskbar().FirstOrDefault(window => !known.Contains(window));
        if (fresh != IntPtr.Zero) Bring(fresh);
        else if (arrived != IntPtr.Zero && known.Contains(AppWindows.InFront()) && AppWindows.InFront() != arrived)
            AppWindows.ComeForward(arrived);
    }

    void Bring(IntPtr window)
    {
        known.Add(window);
        arrived = window;
        arrivedAt = Environment.TickCount;
        if (AppWindows.InFront() != window) AppWindows.Show(window);
    }

    const int AnyProgram = -1;
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int process);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
}
