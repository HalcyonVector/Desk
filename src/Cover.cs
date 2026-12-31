// Tells whether a window hides the whole desktop.
using System;
using System.Drawing;
using System.Text;

static class Cover
{
    // Looks at windows from the top down, and stops at the desktop.
    public static bool IsCovered(Rectangle area)
    {
        bool hit = false;
        Native.EnumWindows(delegate(IntPtr h, IntPtr l)
        {
            if (h == Native.FindWindow("Progman", null)) return false;
            if (!Native.IsWindowVisible(h) || Native.IsIconic(h)) return true;
            int cloaked;
            if (Native.DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;
            int ex = Native.GetWindowLong(h, -20);
            if ((ex & (Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW)) != 0) return true; // overlays
            if ((ex & Native.WS_EX_LAYERED) != 0 && !IsSolidApp(h)) return true;
            if ((ex & 0x200008) == 0x200008) return true; // see-through and always on top
            var name = new StringBuilder(64);
            Native.GetClassName(h, name, 64);
            var n = name.ToString();
            // Windows search, Start and similar panels use a see-through window as big as the screen.
            if (n == "WorkerW" || n == "ShellUXFrameWindowClass" || n == "Windows.UI.Core.CoreWindow") return true;
            Native.RECT r;
            if (Native.DwmGetWindowAttribute(h, 9, out r, 16) != 0) return true;
            if (r.L <= area.Left + 2 && r.T <= area.Top + 2 && r.R >= area.Right - 2 && r.B >= area.Bottom - 4) { hit = true; return false; }
            return true;
        }, IntPtr.Zero);
        return hit;
    }

    // Some ordinary apps, such as Claude's, are layered as well. Maximized and not faded, they do hide the desktop.
    static bool IsSolidApp(IntPtr window)
    {
        uint key, flags;
        byte alpha;
        if (!AppWindows.IsMaximized(window)) return false;
        return !Native.GetLayeredWindowAttributes(window, out key, out alpha, out flags) || (flags & 2) == 0 || alpha == 255;
    }
}
