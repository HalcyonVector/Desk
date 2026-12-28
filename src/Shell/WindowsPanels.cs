// A tap with three or four fingers on the touchpad opens Windows' own search or notifications, without any key that
// WindowsKey could catch. So this waits for those windows, closes them right away and has Desk's opened.
using System;
using System.Diagnostics;
using System.Windows.Forms;

class WindowsPanels : IDisposable
{
    const uint CameForward = 3, Uncloaked = 0x8018;
    const byte Escape = 0x1B;
    // All in milliseconds.
    const int Appearing = 250; // Windows' panel comes forward before it shows. After this it isn't going to
    const int Patience = 700; // Desk's panel opens after this, even when Windows' is still closing
    const int Settling = 500; // Windows may show its panel once more after closing it
    const int GivingUp = 4000;

    readonly Action<string> opened;
    readonly Native.WinEventProc handler;
    readonly IntPtr[] hooks;
    readonly Timer closing = new Timer { Interval = 10 };
    IntPtr hidden; // the panel of Windows that is being closed
    string panel; // Desk's panel of the same kind
    bool waiting, shown; // waiting: Desk's has yet to open. shown: Windows' has been open
    int startedAt, closedAt, pressedAt;

    // Belongs to the thread that makes it, which must keep handling messages.
    public WindowsPanels(Action<string> opened)
    {
        this.opened = opened;
        closing.Tick += delegate { KeepAway(); };
        handler = delegate(IntPtr source, uint what, IntPtr window, int part, int child, uint thread, uint time)
        {
            if (part == 0) Look(window);
        };
        // A panel that kept the keyboard doesn't come forward the next time, but it is uncloaked.
        hooks = new[] { Listen(CameForward), Listen(Uncloaked) };
    }

    IntPtr Listen(uint what) { return Native.SetWinEventHook(what, what, IntPtr.Zero, handler, 0, 0, 0); }

    public void Dispose()
    {
        foreach (var hook in hooks) Native.UnhookWinEvent(hook);
        GiveBack();
        closing.Dispose();
    }

    void Look(IntPtr window)
    {
        string found = PanelFor(window);
        if (found == null || window == hidden) return; // the one being closed is looked after already
        GiveBack();
        hidden = window;
        panel = found;
        waiting = true;
        shown = false;
        startedAt = Environment.TickCount;
        pressedAt = 0;
        KeepAway();
        closing.Start();
    }

    static bool IsClosed(IntPtr window) { return AppWindows.IsCloaked(window); }

    void KeepAway()
    {
        int now = Environment.TickCount, since = now - startedAt;
        // Notifications are never hidden: that leaves them stuck half open, and Windows then ignores the next taps.
        bool hide = panel == "start" && !(IsClosed(hidden) && shown);
        if (hide && Native.IsWindowVisible(hidden)) AppWindows.Hide(hidden);
        bool closed = IsClosed(hidden);
        if (!closed)
        {
            shown = true;
            closedAt = now;
            PressClose(now);
        }
        if (waiting && (closed && (shown || since > Appearing) || since > Patience))
        {
            waiting = false;
            if (closed) closedAt = now;
            // It has the keyboard without showing. Windows takes it for open, and the next tap would only close it.
            if (!shown && AppWindows.InFront() == hidden) PressClose(now);
            opened(panel);
        }
        if (closed && !waiting && now - closedAt > Settling || since > GivingUp) GiveBack();
    }

    // Notifications close with the shortcut that opened them, whoever has the keyboard. Search listens to Escape.
    void PressClose(int now)
    {
        bool notices = panel == "notices";
        if (now - pressedAt < (notices ? 200 : 60)) return;
        if (!notices && AppWindows.InFront() != hidden) return;
        pressedAt = now;
        if (notices) WindowsKey.PressWith((byte)'N');
        else WindowsKey.Press(Escape);
    }

    // Search that was hidden is made visible again once it has closed, or it would stay away when the dock is off.
    void GiveBack()
    {
        closing.Stop();
        if (hidden != IntPtr.Zero && !Native.IsWindowVisible(hidden)) AppWindows.ShowQuietly(hidden);
        hidden = IntPtr.Zero;
        waiting = false;
    }

    static string PanelFor(IntPtr window)
    {
        string program = ProgramOf(window);
        if (program == "SearchHost") return "start"; // opens with its search box ready
        // The same program shows other things too, such as the volume, and only the title tells them apart.
        return program == "ShellExperienceHost" && AppWindows.TitleOf(window) == "Notification Center" ? "notices" : null;
    }

    static string ProgramOf(IntPtr window)
    {
        uint id;
        AppWindows.GetWindowThreadProcessId(window, out id);
        try
        {
            using (var program = Process.GetProcessById((int)id)) return program.ProcessName;
        }
        catch (ArgumentException) { return ""; } // it has just ended
    }
}
