// The first thing Desk does: put the saved wallpaper on the desktop, using only plain Windows calls.
// After a restart the rest of Desk (window library, browser) can take many seconds to load, so this runs
// on its own thread, needs none of that, and stays on top until the finished page is ready behind it.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

static class FirstPicture
{
    const int MostSeconds = 60; // never outlives a page that failed to start
    static readonly WndProc proc = OnMessage; // kept, so it isn't collected while Windows uses it
    static volatile IntPtr window;
    static IntPtr picture;
    static int width, height;
    static volatile bool finished;

    public static string FileIn(string data) { return Path.Combine(data, "poster.bmp"); }
    // Desk's own window goes just below the picture while it shows; zero means the very top.
    public static IntPtr Window { get { return finished ? IntPtr.Zero : window; } }

    public static void Show(string file)
    {
        var t = new Thread(delegate() { try { Run(file); } catch (Exception x) { Program.Log("first picture " + x.Message); } });
        t.IsBackground = true;
        t.Start();
    }

    public static void Hide()
    {
        if (finished) return;
        finished = true;
        if (window != IntPtr.Zero) PostMessage(window, 0x10, IntPtr.Zero, IntPtr.Zero);
    }

    // At sign-in Desk can be quicker than Explorer: wait for the desktop and its icon layer.
    public static IntPtr WaitForDesktop()
    {
        IntPtr desktop = IntPtr.Zero;
        for (int i = 0; i < 1200; i++) // a minute at most
        {
            desktop = FindWindow("Progman", null);
            if (desktop != IntPtr.Zero && (i > 400 || FindWindowEx(desktop, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)) break;
            Thread.Sleep(50);
        }
        return desktop;
    }

    static void Run(string file)
    {
        picture = LoadImage(IntPtr.Zero, file, 0, 0, 0, 0x2010); // from a file, as a ready-made bitmap
        if (picture == IntPtr.Zero) return;
        var info = new BITMAP();
        GetObject(picture, Marshal.SizeOf(typeof(BITMAP)), ref info);
        width = info.Width; height = info.Height;

        IntPtr desktop = WaitForDesktop();
        if (desktop == IntPtr.Zero || finished) return;
        var c = new WNDCLASS { Proc = proc, Name = "DeskFirstPicture", Instance = GetModuleHandle(null) };
        RegisterClass(ref c);
        var area = new RECT();
        SystemParametersInfo(0x30, 0, ref area, 0);
        var at = new POINT { X = area.Left, Y = area.Top };
        ScreenToClient(desktop, ref at);
        // A child of the desktop window; layered because that window has no surface of its own.
        window = CreateWindowEx(0x80004, c.Name, "", 0x40000000, at.X, at.Y, width, height, desktop, IntPtr.Zero, c.Instance, IntPtr.Zero);
        if (window == IntPtr.Zero) { Program.Log("first picture window failed " + Marshal.GetLastWin32Error()); return; }
        SetLayeredWindowAttributes(window, 0, 255, 2);
        SetWindowPos(window, IntPtr.Zero, 0, 0, 0, 0, 0x53); // top, shown, not activated
        UpdateWindow(window);
        Program.Mark("picture");
        SetTimer(window, IntPtr.Zero, MostSeconds * 1000, IntPtr.Zero);
        if (finished) DestroyWindow(window);
        MSG m;
        while (GetMessage(out m, IntPtr.Zero, 0, 0) > 0) DispatchMessage(ref m);
        window = IntPtr.Zero;
        DeleteObject(picture);
    }

    static IntPtr OnMessage(IntPtr h, uint m, IntPtr w, IntPtr l)
    {
        if (m == 0x0F) // paint
        {
            PAINTSTRUCT p;
            IntPtr to = BeginPaint(h, out p), from = CreateCompatibleDC(to), old = SelectObject(from, picture);
            BitBlt(to, 0, 0, width, height, from, 0, 0, 0xCC0020);
            SelectObject(from, old);
            DeleteDC(from);
            EndPaint(h, ref p);
            return IntPtr.Zero;
        }
        if (m == 0x14) return new IntPtr(1); // nothing to erase
        if (m == 0x10 || m == 0x113) { finished = true; DestroyWindow(h); return IntPtr.Zero; }
        if (m == 0x02) { PostQuitMessage(0); return IntPtr.Zero; }
        return DefWindowProc(h, m, w, l);
    }

    delegate IntPtr WndProc(IntPtr h, uint m, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct WNDCLASS { public uint Style; public WndProc Proc; public int ClassExtra, WindowExtra; public IntPtr Instance, Icon, Cursor, Background; public string Menu, Name; }
    [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int Type, Width, Height, WidthBytes; public short Planes, BitsPixel; public IntPtr Bits; }
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr Window; public uint Message; public IntPtr W, L; public uint Time; public POINT At; }
    [StructLayout(LayoutKind.Sequential)] struct PAINTSTRUCT { public IntPtr Dc; public int Erase; public RECT Area; public int Restore, Update; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] Reserved; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string c, string t);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadImage(IntPtr instance, string name, uint type, int w, int h, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern ushort RegisterClass(ref WNDCLASS c);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateWindowEx(int ex, string c, string t, int style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr DefWindowProc(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SystemParametersInfo(uint a, uint b, ref RECT r, uint f);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetMessage(out MSG m, IntPtr h, uint a, uint b);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr DispatchMessage(ref MSG m);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern void PostQuitMessage(int code);
    [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool UpdateWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr h, ref POINT p);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int t, uint f);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, int key, byte alpha, int flags);
    [DllImport("user32.dll")] static extern IntPtr SetTimer(IntPtr h, IntPtr id, uint ms, IntPtr f);
    [DllImport("user32.dll")] static extern IntPtr BeginPaint(IntPtr h, out PAINTSTRUCT p);
    [DllImport("user32.dll")] static extern bool EndPaint(IntPtr h, ref PAINTSTRUCT p);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern int GetObject(IntPtr o, int size, ref BITMAP b);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr d);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr d, IntPtr o);
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, uint op);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr d);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);
}
