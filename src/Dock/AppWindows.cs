// The open windows a taskbar would list, and the app each one belongs to.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

class AppWindow
{
    public IntPtr Handle;
    public string Title;
    public string AppId = ""; // the name Windows groups its windows by, when it has one
    public string Program = "";
}

static class AppWindows
{
    const int ToolWindow = 0x80, AppWindowStyle = 0x40000, NoActivate = 0x08000000;
    static readonly Dictionary<uint, string[]> processes = new Dictionary<uint, string[]>();

    public static List<AppWindow> List()
    {
        var found = new List<AppWindow>();
        var seen = new HashSet<uint>();
        uint self = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        Native.EnumWindows(delegate(IntPtr handle, IntPtr unused)
        {
            if (!BelongsOnTaskbar(handle)) return true;
            string title = TitleOf(handle);
            uint process;
            GetWindowThreadProcessId(handle, out process);
            if (title.Length == 0 || process == self) return true;
            seen.Add(process);
            string[] owner = Owner(process);
            string id = WindowAppId(handle);
            found.Add(new AppWindow { Handle = handle, Title = title, Program = owner[0], AppId = id.Length > 0 ? id : owner[1] });
            return true;
        }, IntPtr.Zero);
        // Windows reuses process numbers, so only programs that still have a window are remembered.
        foreach (uint old in new List<uint>(processes.Keys)) if (!seen.Contains(old)) processes.Remove(old);
        return found;
    }

    public static List<IntPtr> OnTaskbar()
    {
        var found = new List<IntPtr>();
        Native.EnumWindows(delegate(IntPtr handle, IntPtr unused)
        {
            if (BelongsOnTaskbar(handle) && TitleOf(handle).Length > 0) found.Add(handle);
            return true;
        }, IntPtr.Zero);
        return found;
    }

    // Not closed, minimized or gone to the small icons beside the clock.
    public static bool IsOpen(IntPtr handle)
    {
        return Native.IsWindowVisible(handle) && !Native.IsIconic(handle) && !IsCloaked(handle);
    }

    // The app window that is above the others, or zero when the desktop is all there is.
    public static IntPtr Uppermost()
    {
        return OnTaskbar().Find(window => !Native.IsIconic(window));
    }

    public static bool BelongsOnTaskbar(IntPtr handle)
    {
        if (!Native.IsWindowVisible(handle)) return false;
        if (IsCloaked(handle)) return false;
        int style = Native.GetWindowLong(handle, -20);
        if ((style & AppWindowStyle) != 0) return true;
        return (style & (ToolWindow | NoActivate)) == 0 && Native.GetWindow(handle, 4) == IntPtr.Zero;
    }

    // Windows keeps some closed panels, and windows on other virtual desktops, visible but cloaked.
    public static bool IsCloaked(IntPtr handle)
    {
        int cloaked;
        return Native.DwmGetWindowAttribute(handle, 14, out cloaked, 4) == 0 && cloaked != 0;
    }

    public static string TitleOf(IntPtr handle)
    {
        var text = new StringBuilder(256);
        GetWindowText(handle, text, text.Capacity);
        return text.ToString().Trim();
    }

    // The program's path, and its app id when it came from the Store.
    static string[] Owner(uint process)
    {
        string[] known;
        if (processes.TryGetValue(process, out known)) return known;
        known = new[] { "", "" };
        IntPtr open = OpenProcess(0x1000, false, process);
        if (open != IntPtr.Zero)
        {
            var path = new StringBuilder(1024);
            int length = path.Capacity;
            if (QueryFullProcessImageName(open, 0, path, ref length)) known[0] = path.ToString();
            var id = new StringBuilder(256);
            length = id.Capacity;
            if (GetApplicationUserModelId(open, ref length, id) == 0) known[1] = id.ToString();
            CloseHandle(open);
        }
        processes[process] = known;
        return known;
    }

    static string WindowAppId(IntPtr handle)
    {
        IPropertyStore store;
        var wanted = typeof(IPropertyStore).GUID;
        if (SHGetPropertyStoreForWindow(handle, ref wanted, out store) != 0) return "";
        var value = new PropertyValue();
        try
        {
            var appId = new PropertyKey { Group = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Number = 5 };
            if (store.GetValue(ref appId, out value) != 0 || value.Type != 31) return "";
            return Marshal.PtrToStringUni(value.Pointer) ?? "";
        }
        finally
        {
            PropVariantClear(ref value);
            Marshal.ReleaseComObject(store);
        }
    }

    // A window stays "in front" for Windows after it is minimized, so that is left out.
    public static IntPtr InFront()
    {
        var window = GetForegroundWindow();
        return Native.IsIconic(window) ? IntPtr.Zero : window;
    }

    public static void Show(IntPtr handle)
    {
        LowerStuck(handle);
        if (Native.IsIconic(handle)) ShowWindowAsync(handle, 9);
        ComeForward(handle);
    }

    // Windows lets only the program you are using change windows. Being joined to it for a moment counts as that.
    public static void ComeForward(IntPtr handle)
    {
        SetForegroundWindow(handle);
        var front = GetForegroundWindow();
        if (front == handle) return;
        uint unused, there = GetWindowThreadProcessId(front, out unused), here = GetCurrentThreadId();
        AttachThreadInput(here, there, true);
        SetForegroundWindow(handle);
        AttachThreadInput(here, there, false);
        if (GetForegroundWindow() == handle) return;
        WindowsKey.PressUnused(); // Windows lets the program that pressed a key last come forward
        SetForegroundWindow(handle);
    }

    // A maximized window can be left always on top, and then every app you open stays hidden behind it.
    // One that you pinned yourself with PowerToys is left alone.
    public static void LowerStuck(IntPtr except)
    {
        const uint KeepPlaceQuietly = 0x4013; // not moved, sized or activated, and not waiting for a busy program
        foreach (var window in OnTaskbar())
        {
            if (window == except || !IsOnTop(window) || !IsMaximized(window)) continue;
            if (GetProp(window, "AlwaysOnTop_Pinned") != IntPtr.Zero) continue;
            Native.SetWindowPos(window, (IntPtr)(-2), 0, 0, 0, 0, KeepPlaceQuietly);
        }
    }

    // One by one, because Explorer's own command for this can leave windows always on top afterwards.
    public static void MinimizeAll()
    {
        const int MinimizeQuietly = 7;
        // First, or Windows would give the keyboard to the dock or the notch once the last window is gone.
        ComeForward(Native.FindWindow("Progman", null));
        foreach (var window in OnTaskbar())
            if (!Native.IsIconic(window)) ShowWindowAsync(window, MinimizeQuietly);
    }

    public static void Minimize(IntPtr handle) { ShowWindowAsync(handle, 6); }
    public static void Hide(IntPtr handle) { ShowWindowAsync(handle, 0); }
    public static void ShowQuietly(IntPtr handle) { ShowWindowAsync(handle, 8); } // without bringing it forward
    public static void Close(IntPtr handle) { PostMessage(handle, 0x10, IntPtr.Zero, IntPtr.Zero); }
    public static IntPtr At(Point screen) { return WindowFromPoint(screen); }
    public static bool IsOnTop(IntPtr handle) { return (Native.GetWindowLong(handle, -20) & 8) != 0; }
    public static bool IsMaximized(IntPtr handle) { return IsZoomed(handle); }

    // What you see of a window, without the invisible edge Windows adds for resizing.
    public static Rectangle Bounds(IntPtr handle)
    {
        Native.RECT area;
        if (Native.DwmGetWindowAttribute(handle, 9, out area, 16) != 0) return Rectangle.Empty;
        return Rectangle.FromLTRB(area.L, area.T, area.R, area.B);
    }

    [StructLayout(LayoutKind.Sequential)] struct PropertyKey { public Guid Group; public int Number; }
    [StructLayout(LayoutKind.Sequential)]
    struct PropertyValue { public short Type, A, B, C; public IntPtr Pointer, More; }

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetAt(int index, out PropertyKey key);
        [PreserveSig] int GetValue(ref PropertyKey key, out PropertyValue value);
    }

    [DllImport("shell32.dll")]
    static extern int SHGetPropertyStoreForWindow(IntPtr handle, ref Guid wanted, out IPropertyStore store);
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropertyValue value);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr handle, out uint process);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetWindowText(IntPtr handle, StringBuilder text, int length);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr handle, int how);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetProp(IntPtr handle, string name);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr handle);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint one, uint other, bool join);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point screen);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr handle);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr handle, uint message, IntPtr a, IntPtr b);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int access, bool inherit, uint process);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder path, ref int length);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern int GetApplicationUserModelId(IntPtr process, ref int length, StringBuilder id);
}
