// Decides when the dock is on screen: on the desktop and beside windows that leave room for it,
// or when the pointer rests on the bottom edge. Never over a full-screen video or game.
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class DockPresence
{
    const int Caption = 0xC00000;
    static readonly string[] Panels = { "Windows.UI.Core.CoreWindow", "ControlCenterWindow", "ShellUXFrameWindowClass" };
    static readonly TimeSpan Linger = TimeSpan.FromMilliseconds(450), Rest = TimeSpan.FromMilliseconds(150);

    DateTime edgeSince = DateTime.MaxValue, awaySince = DateTime.MaxValue;
    bool called; // brought up from the bottom edge
    bool dismissed; // just used, so the pointer still being there doesn't hold it up

    public static bool IsDesktop(IntPtr window)
    {
        string name = Native.ClassOf(window);
        return window == IntPtr.Zero || name == "Progman" || name == "WorkerW";
    }

    // Start, quick settings or notifications is open and leaves room for a slim dock below it.
    public bool Slim { get; private set; }

    public static bool PanelInFront()
    {
        var window = AppWindows.InFront();
        return Array.IndexOf(Panels, Native.ClassOf(window)) >= 0 && !AppWindows.IsCloaked(window);
    }

    // Where one of Windows' own panels is, when it would touch the dock.
    static Rectangle PanelOver(Rectangle dock)
    {
        if (!PanelInFront()) return Rectangle.Empty;
        var panel = AppWindows.Bounds(AppWindows.InFront());
        return panel.IntersectsWith(dock) ? panel : Rectangle.Empty;
    }

    // An app was chosen: make way for it at once.
    public void Dismiss()
    {
        dismissed = true;
        called = false;
    }

    public bool Wanted(IntPtr active, Rectangle dock, bool shown, float slimRoom)
    {
        var screen = Screen.PrimaryScreen.Bounds;
        Slim = false;
        if (FillsScreen(active, screen)) return called = false;
        var panel = PanelOver(dock);
        if (!panel.IsEmpty)
        {
            called = false;
            return Slim = panel.Bottom <= screen.Bottom - (int)slimRoom; // full-screen search leaves none
        }
        bool room = IsDesktop(active) || Native.IsIconic(active) || !AppWindows.Bounds(active).IntersectsWith(dock);
        var pointer = Cursor.Position;
        bool over = dock.Contains(pointer) || pointer.X >= dock.Left && pointer.X < dock.Right && pointer.Y >= dock.Top;
        if (!over) dismissed = false;
        if (dismissed) called = false;
        else if (shown && over)
        {
            called = true;
            awaySince = DateTime.MaxValue;
        }
        else if (!shown) CheckEdge(pointer, screen);
        else if (called)
        {
            if (awaySince == DateTime.MaxValue) awaySince = DateTime.Now;
            if (DateTime.Now - awaySince > Linger) called = false;
        }
        return room || called;
    }

    // Resting there for a moment, so passing by or clicking a button near the edge doesn't bring it up.
    void CheckEdge(Point pointer, Rectangle screen)
    {
        bool edge = screen.Contains(pointer) && pointer.Y >= screen.Bottom - 2 && Control.MouseButtons == MouseButtons.None;
        if (!edge) edgeSince = DateTime.MaxValue;
        else if (edgeSince == DateTime.MaxValue) edgeSince = DateTime.Now;
        called = edge && DateTime.Now - edgeSince >= Rest;
        awaySince = DateTime.MaxValue;
    }

    static bool FillsScreen(IntPtr window, Rectangle screen)
    {
        int state;
        if (SHQueryUserNotificationState(out state) == 0 && (state == 3 || state == 4)) return true; // a game, or presenting
        if (IsDesktop(window) || Native.IsIconic(window)) return false;
        if (!AppWindows.Bounds(window).Contains(screen)) return false;
        // A maximized window is as big as the screen too, but it still has a title bar.
        return !AppWindows.IsMaximized(window) || (Native.GetWindowLong(window, -16) & Caption) != Caption;
    }

    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
}
