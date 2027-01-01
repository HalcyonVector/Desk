// Opens Desk's own panels with the usual keys while the dock is on: the Windows key for Start, Windows+A for quick
// settings and Windows+N for notifications. Alt+Tab and Windows+Tab go to SwitchKeys. It only looks for those keys. Nothing that is typed is kept or passed on.
using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class WindowsKey : IDisposable
{
    const int Left = 0x5B, Right = 0x5C;
    const byte Unused = 0xE8; // a key that does nothing. Pressed with the Windows key, it stops Windows' own Start
    const int Renewing = 5000; // milliseconds
    static readonly IntPtr Ours = (IntPtr)0x4465736B; // marks the keys sent from here

    readonly Action<string> pressed;
    readonly SwitchKeys switching;
    readonly KeyProc handler;
    readonly Timer renewal = new Timer { Interval = Renewing };
    IntPtr hook;
    bool alone;
    int swallowed;

    // Belongs to the thread that makes it, which must keep handling messages.
    public WindowsKey(Action<string> pressed, SwitchKeys switching)
    {
        this.switching = switching;
        this.pressed = pressed;
        handler = Look;
        hook = Listen();
        renewal.Tick += delegate { Renew(); };
        renewal.Start();
    }

    public void Dispose()
    {
        renewal.Dispose();
        UnhookWindowsHookEx(hook);
    }

    IntPtr Listen()
    {
        var made = SetWindowsHookEx(13, handler, GetModuleHandle(null), 0);
        if (made == IntPtr.Zero) Program.Log("windows key: " + Marshal.GetLastWin32Error());
        return made;
    }

    // Windows drops a hook that answered too late a few times, and never says so. A new one makes up for that.
    void Renew()
    {
        var made = Listen();
        if (made == IntPtr.Zero) return;
        UnhookWindowsHookEx(hook);
        hook = made;
    }

    IntPtr Look(int code, IntPtr what, IntPtr data)
    {
        if (code == 0)
        {
            var key = (KeyData)Marshal.PtrToStructure(data, typeof(KeyData));
            if (key.Extra != Ours && Handle(key.Key, (key.Flags & 0x80) != 0)) return (IntPtr)1;
        }
        return CallNextHookEx(hook, code, what, data);
    }

    // Gives true for a key that Windows should not see.
    bool Handle(int key, bool released)
    {
        if (key == Left || key == Right) return HandleWindows(key, released);
        if (!released) alone = false;
        if (switching.Handle(key, released)) return true;
        if (released)
        {
            if (key != swallowed) return false;
            swallowed = 0;
            return true;
        }
        string panel = key == 'A' ? "quick" : key == 'N' ? "notices" : null;
        if (panel == null || !IsDown(Left) && !IsDown(Right)) return false;
        if (IsDown(0x10) || IsDown(0x11) || IsDown(0x12)) return false; // another shortcut, with Shift, Ctrl or Alt
        if (key == swallowed) return true; // held down
        swallowed = key;
        PressUnused();
        pressed(panel);
        return true;
    }

    bool HandleWindows(int key, bool released)
    {
        if (!released)
        {
            alone = true;
            return false;
        }
        if (!alone) return false;
        alone = false;
        PressUnused();
        keybd_event((byte)key, 0, 1 | 2, Ours);
        pressed("start");
        return true;
    }

    public static void PressUnused() { Press(Unused); }

    public static void Press(byte key)
    {
        keybd_event(key, 0, 0, Ours);
        keybd_event(key, 0, 2, Ours);
    }

    // A shortcut with the Windows key that goes to Windows itself.
    public static void PressWith(byte key)
    {
        keybd_event(Left, 0, 1, Ours);
        Press(key);
        keybd_event(Left, 0, 1 | 2, Ours);
    }

    static bool IsDown(int key) { return GetAsyncKeyState(key) < 0; }

    delegate IntPtr KeyProc(int code, IntPtr what, IntPtr data);
    [StructLayout(LayoutKind.Sequential)] struct KeyData { public int Key, Scan, Flags, Time; public IntPtr Extra; }
    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int kind, KeyProc handler, IntPtr program, int thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr what, IntPtr data);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, int flags, IntPtr extra);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
}
