// Whether you are at the laptop. Messages only count their time on screen while somebody can see them.
using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class Presence
{
    const int Away = 60 * 1000; // milliseconds without a key or the pointer moving

    // A film, a game or a presentation needs neither, so a full screen counts as being there.
    public static bool IsHere
    {
        get
        {
            var last = new LastInput { Size = Marshal.SizeOf(typeof(LastInput)) };
            if (!GetLastInputInfo(ref last) || unchecked(Environment.TickCount - last.Time) < Away) return true;
            return DockPresence.FillsScreen(AppWindows.InFront(), Screen.PrimaryScreen.Bounds);
        }
    }

    [StructLayout(LayoutKind.Sequential)] struct LastInput { public int Size, Time; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput last);
}
