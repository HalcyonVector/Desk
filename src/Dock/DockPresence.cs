// Decides when the dock is on screen: on the desktop and beside windows that leave room for it,
// or when the pointer rests on the bottom edge. Over a full-screen video or game only the Windows key brings it up,
// and like the Windows taskbar it then stays for as long as the pointer is on it.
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
    bool summoned; // came up with Start or another of Desk's panels, which also works over a full-screen window
    bool dismissed; // just used, so the pointer still being there doesn't hold it up

    public static bool IsDesktop(IntPtr window)
    {
        string name = Native.ClassOf(window);
        return window == IntPtr.Zero || name == "Progman" || name == "WorkerW";
    }

    // Start, search, quick settings and notifications open where the dock is, so it steps aside for them.
    static bool PanelOpen(Rectangle dock)
    {
        var window = AppWindows.InFront();
        if (Array.IndexOf(Panels, Native.ClassOf(window)) < 0 || AppWindows.IsCloaked(window)) return false;
        return AppWindows.Bounds(window).IntersectsWith(dock);
    }

    // Start or another of Desk's panels opened, and the dock with it.
    public void Summon()
    {
        summoned = true;
        dismissed = false;
    }

    // An app was chosen: make way for it at once.
    public void Dismiss()
    {
        dismissed = true;
        called = false;
    }

    public bool Wanted(IntPtr active, Rectangle dock, bool shown)
    {
        var screen = Screen.PrimaryScreen.Bounds;
        bool kept = summoned && shown;
        if (PanelOpen(dock) || !kept && FillsScreen(active, screen)) return called = summoned = false;
        bool room = IsDesktop(active) || Native.IsIconic(active) || !Covers(AppWindows.Bounds(active), dock);
        var pointer = Cursor.Position;
        bool across = pointer.X >= dock.Left && pointer.X < dock.Right;
        // The whole edge brings the dock up, so the whole edge holds it. Otherwise it would come and go beside the dock.
        bool over = across && pointer.Y >= dock.Top || AtEdge(pointer, screen);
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
        summoned = kept && called; // leaving the dock ends it
        return room || called;
    }

    // A window that only touches the top of the dock leaves it in place.
    static bool Covers(Rectangle window, Rectangle dock)
    {
        int touch = dock.Height / 3;
        return window.IntersectsWith(Rectangle.FromLTRB(dock.Left, dock.Top + touch, dock.Right, dock.Bottom));
    }

    static bool AtEdge(Point pointer, Rectangle screen)
    {
        return screen.Contains(pointer) && pointer.Y >= screen.Bottom - 2;
    }

    // Resting there for a moment, so passing by or clicking a button near the edge doesn't bring it up.
    void CheckEdge(Point pointer, Rectangle screen)
    {
        bool edge = AtEdge(pointer, screen) && Control.MouseButtons == MouseButtons.None;
        if (!edge) edgeSince = DateTime.MaxValue;
        else if (edgeSince == DateTime.MaxValue) edgeSince = DateTime.Now;
        called = edge && DateTime.Now - edgeSince >= Rest;
        awaySince = DateTime.MaxValue;
    }

    public static bool FillsScreen(IntPtr window, Rectangle screen)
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
