// Decides when the notch is on screen: whenever the top edge is free, or when the pointer rests there.
// A maximized window has its tabs or title at the top, so the notch steps aside for it.
using System;
using System.Drawing;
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
        bool still = Control.MouseButtons == MouseButtons.None;
        bool edge = still && pointer.Y <= screen.Top + 1 && pointer.X >= place.Left && pointer.X < place.Right;
        if (!edge) edgeSince = DateTime.MaxValue;
        else if (edgeSince == DateTime.MaxValue) edgeSince = DateTime.Now;
        called = edge && DateTime.Now - edgeSince >= Rest;
        awaySince = DateTime.MaxValue;
    }
}
