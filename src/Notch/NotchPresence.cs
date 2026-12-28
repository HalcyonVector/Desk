// Decides when the notch is on screen: whenever the top edge is free, or when the pointer rests there.
// A maximized window has its tabs or title at the top, so the notch steps aside for it.
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

class NotchPresence
{
    static readonly TimeSpan Rest = TimeSpan.FromMilliseconds(300), Linger = TimeSpan.FromMilliseconds(500);

    DateTime edgeSince = DateTime.MaxValue, awaySince = DateTime.MaxValue;
    bool called; // brought down from the top edge

    public void Dismiss() { called = false; }

    // busy: it is open or has something to say, so a window underneath makes no difference.
    public bool Wanted(Rectangle place, bool shown, bool busy)
    {
        var screen = Screen.PrimaryScreen.Bounds;
        var active = AppWindows.InFront();
        if (DockPresence.FillsScreen(active, screen)) return called = false;
        if (busy) return true;
        CheckPointer(place, screen, shown);
        bool free = DockPresence.IsDesktop(active) || Native.IsIconic(active);
        return called || free || !AppWindows.Bounds(active).IntersectsWith(place);
    }

    void CheckPointer(Rectangle place, Rectangle screen, bool shown)
    {
        var pointer = Cursor.Position;
        if (shown && called)
        {
            if (place.Contains(pointer)) awaySince = DateTime.MaxValue;
            else if (awaySince == DateTime.MaxValue) awaySince = DateTime.Now;
            else if (DateTime.Now - awaySince > Linger) called = false;
            return;
        }
        // A window dragged to the top is being maximized, but a file may be on its way to the shelf.
        bool still = Control.MouseButtons == MouseButtons.None || pointer.Y <= screen.Top + 1 && IsDraggingFiles();
        bool edge = still && pointer.Y <= screen.Top + 1 && pointer.X >= place.Left && pointer.X < place.Right;
        if (!edge) edgeSince = DateTime.MaxValue;
        else if (edgeSince == DateTime.MaxValue) edgeSince = DateTime.Now;
        called = edge && DateTime.Now - edgeSince >= Rest;
        awaySince = DateTime.MaxValue;
    }

    // While something is dragged from one program to another, Windows gives the mouse to a hidden window of this kind.
    static bool IsDraggingFiles()
    {
        var info = new ThreadInfo { Size = Marshal.SizeOf(typeof(ThreadInfo)) };
        if (!GetGUIThreadInfo(0, ref info) || info.Capture == IntPtr.Zero) return false;
        var name = new StringBuilder(64);
        GetClassName(info.Capture, name, name.Capacity);
        return name.ToString() == "CLIPBRDWNDCLASS";
    }

    [StructLayout(LayoutKind.Sequential)]
    struct ThreadInfo
    {
        public int Size, Flags;
        public IntPtr Active, Focus, Capture, MenuOwner, MoveSize, Caret;
        public Native.RECT CaretPlace;
    }

    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread, ref ThreadInfo info);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassName(IntPtr window, StringBuilder name, int length);
}
