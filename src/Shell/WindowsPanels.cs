// A tap with three or four fingers on the touchpad opens Windows' own search or notifications, without any key that
// WindowsKey could catch. So this waits for those windows, closes them before they are seen and has Desk's opened.
using System;
using System.Diagnostics;
using System.Windows.Forms;

class WindowsPanels : IDisposable
{
    const uint CameForward = 3;
    const byte Escape = 0x1B;
    const int Opening = 700; // milliseconds in which Windows may still show its panel
    const int Patience = 500; // milliseconds after which Desk's panel opens in any case
    const int Again = 60; // milliseconds between tries to close it, as it doesn't listen from the very start

    readonly Action<string> opened;
    readonly Native.WinEventProc handler;
    readonly IntPtr hook;
    readonly Timer closing = new Timer { Interval = 10 };
    IntPtr hidden; // the panel of Windows that is being closed
    string waiting; // the panel of Desk's to open after that
    int hiddenAt, pressedAt;

    // Belongs to the thread that makes it, which must keep handling messages.
    public WindowsPanels(Action<string> opened)
    {
        this.opened = opened;
        closing.Tick += delegate { KeepAway(); };
        handler = delegate(IntPtr source, uint what, IntPtr window, int part, int child, uint thread, uint time)
        {
            Look(window);
        };
        hook = Native.SetWinEventHook(CameForward, CameForward, IntPtr.Zero, handler, 0, 0, 0);
    }

    public void Dispose()
    {
        Native.UnhookWinEvent(hook);
        GiveBack();
        closing.Dispose();
    }

    void Look(IntPtr window)
    {
        string panel = PanelFor(window);
        if (panel == null || window == hidden && waiting != null) return;
        GiveBack();
        hidden = window;
        waiting = panel;
        hiddenAt = Environment.TickCount;
        AppWindows.Hide(window);
        PressEscape();
        closing.Start();
    }

    // Windows shows its panel once more when its contents are ready, some time after it came forward.
    void KeepAway()
    {
        int since = Environment.TickCount - hiddenAt;
        if (Native.IsWindowVisible(hidden)) AppWindows.Hide(hidden);
        bool closed = AppWindows.InFront() != hidden;
        if (waiting != null && (closed || since > Patience))
        {
            opened(waiting);
            waiting = null;
        }
        if (!closed && waiting != null && Environment.TickCount - pressedAt > Again) PressEscape();
        if (since > Opening && AppWindows.IsCloaked(hidden)) GiveBack();
    }

    void PressEscape()
    {
        pressedAt = Environment.TickCount;
        if (AppWindows.InFront() == hidden) WindowsKey.Press(Escape);
    }

    // Once Windows has closed its panel, it can be visible again, or it would stay away when the dock is off.
    void GiveBack()
    {
        closing.Stop();
        if (hidden != IntPtr.Zero) AppWindows.ShowQuietly(hidden);
        hidden = IntPtr.Zero;
        waiting = null;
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
