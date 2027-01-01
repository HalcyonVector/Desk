// A tap with three or four fingers on the touchpad opens Windows' own search or notifications, without any key that
// WindowsKey could catch. Windows' Start can open too, while a program with more rights than Desk has the keyboard.
// So this waits for those windows, closes them right away and has Desk's opened.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;

class WindowsPanels : IDisposable
{
    const uint CameForward = 3, Uncloaked = 0x8018;
    const byte Escape = 0x1B;
    const int ExtendedStyle = -20;
    const long Layered = 0x80000;
    // All in milliseconds.
    const int Appearing = 250; // Windows' panel comes forward before it shows. After this it isn't going to
    const int Patience = 700; // Desk's panel opens after this, even when Windows' is still closing
    const int Settling = 500; // Windows may show its panel once more after closing it
    const int GivingUp = 4000;
    const int Again = 60; // between two presses of Escape
    const int Stubborn = 900; // a panel without the keyboard is still open after this

    readonly Action<string> opened;
    readonly Native.WinEventProc handler;
    readonly IntPtr[] hooks;
    readonly Timer closing = new Timer { Interval = 10 };
    readonly List<IntPtr> hidden = new List<IntPtr>(); // the panel of Windows that is being closed. Start has two windows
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
        if (found == null || hidden.Contains(window)) return; // the one being closed is looked after already
        if (hidden.Count > 0 && found == panel)
        {
            hidden.Add(window);
            KeepAway();
            return;
        }
        GiveBack();
        hidden.Add(window);
        panel = found;
        waiting = true;
        shown = false;
        startedAt = Environment.TickCount;
        pressedAt = startedAt;
        if (AppWindows.InFront() == window) pressedAt -= Again;
        if (found == "notices") SeeThrough(window, true);
        KeepAway();
        closing.Start();
    }

    bool IsClosed { get { return hidden.All(AppWindows.IsCloaked); } }

    bool IsInFront { get { return hidden.Contains(AppWindows.InFront()); } }

    void KeepAway()
    {
        int now = Environment.TickCount, since = now - startedAt;
        // Notifications are never hidden: that leaves them stuck half open, and Windows then ignores the next taps.
        if (panel == "start" && !(IsClosed && shown))
        {
            foreach (var window in hidden.Where(Native.IsWindowVisible)) AppWindows.Hide(window);
        }
        bool closed = IsClosed;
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
            if (!shown && IsInFront) PressClose(now);
            opened(panel);
        }
        if (closed && !waiting && now - closedAt > Settling || since > GivingUp) GiveBack();
    }

    // Escape only ever closes. The shortcut would open a panel again that is still fading out, so it is the last resort.
    void PressClose(int now)
    {
        bool inFront = IsInFront;
        if (now - pressedAt < (inFront ? Again : Stubborn)) return;
        pressedAt = now;
        if (inFront) WindowsKey.Press(Escape);
        else if (panel == "notices") WindowsKey.PressWith((byte)'N');
    }

    // Search that was hidden is made visible again once it has closed, or it would stay away when the dock is off.
    void GiveBack()
    {
        closing.Stop();
        foreach (var window in hidden)
        {
            if (panel == "notices") SeeThrough(window, false);
            if (!Native.IsWindowVisible(window)) AppWindows.ShowQuietly(window);
        }
        hidden.Clear();
        waiting = false;
    }

    // Keeps a panel out of sight while it fades out, without hiding it.
    static void SeeThrough(IntPtr window, bool on)
    {
        long style = Native.GetWindowLongPtr(window, ExtendedStyle).ToInt64();
        if (on) Native.SetWindowLongPtr(window, ExtendedStyle, new IntPtr(style | Layered));
        Native.SetLayeredWindowAttributes(window, 0, (byte)(on ? 0 : 255), 2);
        if (!on) Native.SetWindowLongPtr(window, ExtendedStyle, new IntPtr(style & ~Layered));
    }

    static string PanelFor(IntPtr window)
    {
        // Each of these programs has small helper windows as well, which open along with the panel.
        if (Native.ClassOf(window) != "Windows.UI.Core.CoreWindow") return null;
        string program = ProgramOf(window);
        if (program == "SearchHost" || program == "StartMenuExperienceHost") return "start";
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
