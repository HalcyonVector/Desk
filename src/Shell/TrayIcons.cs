// The small icons other programs keep beside the clock. Programs send them to whichever window Windows calls
// its tray, so while the dock is on Desk stands in for it, and passes everything on to Explorer's own as well.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

class TrayIcon
{
    public string Key;
    public IntPtr Window, Picture;
    public uint Process;
    public uint Number, Message, Version;
    public string Tip = "";
    public bool Hidden;
}

class TrayIcons : IDisposable
{
    const string ClassName = "Shell_TrayWnd";
    const int CopyData = 0x4A, Command = 0x111, User = 0x400;
    const int HasMessage = 1, HasIcon = 2, HasTip = 4, HasState = 8, HasGuid = 0x20;
    // Explorer's own sound, network and battery, which the dock already shows.
    static readonly string[] OnDock =
    {
        "7820ae73-23e3-4229-82c1-e41cb67d5b9c", "7820ae74-23e3-4229-82c1-e41cb67d5b9c", "7820ae75-23e3-4229-82c1-e41cb67d5b9c",
    };
    enum Ask { Add, Modify, Delete, Focus, Version }

    readonly List<TrayIcon> icons = new List<TrayIcon>(); // in the order they arrived; also its own lock
    readonly WindowProc handler; // kept, or the garbage collector would take it from under Windows
    readonly IntPtr window;
    Point clicked;

    // Belongs to the thread that makes it, which must keep handling messages.
    public TrayIcons()
    {
        handler = Handle;
        var setup = new WindowClass
        {
            Handler = Marshal.GetFunctionPointerForDelegate(handler),
            Program = GetModuleHandle(null),
            Name = ClassName,
        };
        RegisterClass(ref setup);
        window = CreateWindowEx(0x8 | 0x80, ClassName, "", unchecked((int)0x80000000), 0, 0, 0, 0,
            IntPtr.Zero, IntPtr.Zero, setup.Program, IntPtr.Zero);
        if (window == IntPtr.Zero) throw new InvalidOperationException("no tray window: " + Marshal.GetLastWin32Error());
        ChangeWindowMessageFilterEx(window, CopyData, 1, IntPtr.Zero); // also from programs with fewer rights
        StayFirst();
        // Programs answer this by sending their icons again.
        SendNotifyMessage((IntPtr)0xFFFF, RegisterWindowMessage("TaskbarCreated"), IntPtr.Zero, IntPtr.Zero);
    }

    public void Dispose()
    {
        DestroyWindow(window);
        UnregisterClass(ClassName, GetModuleHandle(null));
        lock (icons)
        {
            foreach (var icon in icons) DestroyIcon(icon.Picture);
            icons.Clear();
        }
    }

    // Programs look for the topmost window of this kind, and Explorer sometimes puts its own above it.
    public void StayFirst()
    {
        if (Native.FindWindow(ClassName, null) != window) Native.SetWindowPos(window, (IntPtr)(-1), 0, 0, 0, 0, 0x13);
    }

    // Explorer's own, whoever stands in front of it.
    public static IntPtr Explorers()
    {
        uint self = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        IntPtr found = IntPtr.Zero;
        while ((found = FindWindowEx(IntPtr.Zero, found, ClassName, null)) != IntPtr.Zero)
        {
            uint owner;
            AppWindows.GetWindowThreadProcessId(found, out owner);
            if (owner != self && FindWindowEx(found, IntPtr.Zero, "TrayNotifyWnd", null) != IntPtr.Zero) return found;
        }
        return IntPtr.Zero;
    }

    /* ---------- what programs send ---------- */

    IntPtr Handle(IntPtr handle, int message, IntPtr a, IntPtr b)
    {
        if (handle != window && message != CopyData) return DefWindowProc(handle, message, a, b);
        if (message == CopyData)
        {
            try { return Received(a, b); }
            catch (Exception problem) { Program.Log("tray " + problem.Message); }
            return IntPtr.Zero;
        }
        if (message < User && message != Command) return DefWindowProc(handle, message, a, b);
        var explorer = Explorers(); // it also takes commands, such as minimizing every window
        return explorer == IntPtr.Zero ? IntPtr.Zero : Pass(explorer, message, a, b);
    }

    IntPtr Received(IntPtr a, IntPtr b)
    {
        var data = (CopiedData)Marshal.PtrToStructure(b, typeof(CopiedData));
        if (data.Kind == (IntPtr)3) return WhereIs(data);
        var explorer = Explorers();
        var answer = explorer == IntPtr.Zero ? IntPtr.Zero : Pass(explorer, CopyData, a, b);
        // Explorer refuses an icon it already has, but here it is wanted.
        if (data.Kind == (IntPtr)1 && data.Size >= 8 + 280 && Take(data.Bytes, data.Size)) return (IntPtr)1;
        return answer;
    }

    // Without waiting for ever for an Explorer that hangs.
    static IntPtr Pass(IntPtr to, int message, IntPtr a, IntPtr b)
    {
        IntPtr answer;
        return SendMessageTimeout(to, message, a, b, 2, 2000, out answer) == IntPtr.Zero ? IntPtr.Zero : answer;
    }

    // The layout is the same for 32-bit and 64-bit programs. Gives true when the icon is on Desk's list.
    bool Take(IntPtr bytes, int size)
    {
        var ask = (Ask)Marshal.ReadInt32(bytes, 4);
        IntPtr icon = bytes + 8;
        int flags = Marshal.ReadInt32(icon, 12);
        var owner = (IntPtr)Marshal.ReadInt32(icon, 4);
        uint number = (uint)Marshal.ReadInt32(icon, 8);
        string key = owner.ToInt64() + " " + number;
        if ((flags & HasGuid) != 0 && size >= 8 + 952) key = Marshal.PtrToStructure(icon + 936, typeof(Guid)).ToString();
        lock (icons)
        {
            var known = icons.Find(one => one.Key == key);
            if (ask == Ask.Delete)
            {
                if (known != null) Drop(known);
                return known != null;
            }
            if (ask == Ask.Version && known != null) known.Version = (uint)Marshal.ReadInt32(icon, 800);
            if (ask == Ask.Focus || ask == Ask.Version) return known != null;
            if (known == null)
            {
                if ((flags & HasIcon) == 0) return false;
                known = new TrayIcon { Key = key };
                icons.Add(known);
            }
            known.Window = owner;
            known.Number = number;
            AppWindows.GetWindowThreadProcessId(owner, out known.Process);
            Update(known, icon, flags);
            return true;
        }
    }

    static void Update(TrayIcon known, IntPtr icon, int flags)
    {
        if ((flags & HasMessage) != 0) known.Message = (uint)Marshal.ReadInt32(icon, 16);
        if ((flags & HasTip) != 0) known.Tip = Text(icon + 24, 128);
        if ((flags & HasState) != 0 && (Marshal.ReadInt32(icon, 284) & 1) != 0) known.Hidden = (Marshal.ReadInt32(icon, 280) & 1) != 0;
        if ((flags & HasIcon) == 0) return;
        // A copy, because a program may throw its own away right after sending it.
        var copy = CopyIcon((IntPtr)Marshal.ReadInt32(icon, 20));
        if (copy == IntPtr.Zero) return;
        DestroyIcon(known.Picture);
        known.Picture = copy;
    }

    static string Text(IntPtr start, int longest)
    {
        string all = Marshal.PtrToStringUni(start, longest);
        int end = all.IndexOf('\0');
        return end < 0 ? all : all.Substring(0, end);
    }

    void Drop(TrayIcon icon)
    {
        DestroyIcon(icon.Picture);
        icons.Remove(icon);
    }

    // Some programs ask where their icon is, to open their window beside it.
    IntPtr WhereIs(CopiedData data)
    {
        if (data.Size < 8) return IntPtr.Zero;
        int corner = Marshal.ReadInt32(data.Bytes, 4) == 1 ? -12 : 12;
        int x = clicked.X + corner, y = clicked.Y + corner;
        return (IntPtr)((y << 16) | (x & 0xFFFF));
    }

    /* ---------- for the panel ---------- */

    public List<Dictionary<string, object>> List()
    {
        lock (icons)
        {
            foreach (var gone in icons.Where(icon => !IsWindow(icon.Window)).ToList()) Drop(gone);
            return icons.Where(icon => !icon.Hidden && icon.Picture != IntPtr.Zero && !OnDock.Contains(icon.Key)).Select(Describe).ToList();
        }
    }

    static Dictionary<string, object> Describe(TrayIcon icon)
    {
        using (var picture = Icon.FromHandle(icon.Picture))
        using (var bitmap = picture.ToBitmap())
        using (var bytes = new MemoryStream())
        {
            bitmap.Save(bytes, ImageFormat.Png);
            return new Dictionary<string, object>
            {
                { "key", icon.Key },
                { "tip", icon.Tip.Trim().Length > 0 ? icon.Tip.Trim() : NameOf(icon.Process) },
                { "picture", "data:image/png;base64," + Convert.ToBase64String(bytes.ToArray()) },
            };
        }
    }

    static string NameOf(uint process)
    {
        try { using (var program = System.Diagnostics.Process.GetProcessById((int)process)) return program.ProcessName; }
        catch (ArgumentException) { return ""; } // it has just ended
    }

    // button: left, right or double. Tells the program the same things Windows would.
    public void Click(string key, string button, Point at)
    {
        TrayIcon icon;
        lock (icons) icon = icons.Find(one => one.Key == key);
        if (icon == null) return;
        clicked = at;
        AllowSetForegroundWindow(icon.Process);
        Tell(icon, 0x200, at); // the pointer is over it
        if (button == "right")
        {
            Tell(icon, 0x204, at);
            Tell(icon, 0x205, at);
            if (icon.Version >= 3) Tell(icon, 0x7B, at);
            return;
        }
        Tell(icon, button == "double" ? 0x203 : 0x201, at);
        Tell(icon, 0x202, at);
        if (icon.Version >= 3 && button != "double") Tell(icon, User, at);
    }

    static void Tell(TrayIcon icon, int what, Point at)
    {
        bool modern = icon.Version >= 4;
        var a = modern ? (IntPtr)((at.Y << 16) | (at.X & 0xFFFF)) : (IntPtr)icon.Number;
        var b = modern ? (IntPtr)(int)((icon.Number << 16) | (uint)what) : (IntPtr)what;
        SendNotifyMessage(icon.Window, (int)icon.Message, a, b);
    }

    delegate IntPtr WindowProc(IntPtr handle, int message, IntPtr a, IntPtr b);

    [StructLayout(LayoutKind.Sequential)] struct CopiedData { public IntPtr Kind; public int Size; public IntPtr Bytes; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct WindowClass
    {
        public int Style;
        public IntPtr Handler;
        public int ClassExtra, WindowExtra;
        public IntPtr Program, Icon, Cursor, Background;
        public string Menu, Name;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern short RegisterClass(ref WindowClass setup);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool UnregisterClass(string name, IntPtr program);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CreateWindowEx(int extra, string name, string title, int style, int x, int y, int width, int height,
        IntPtr parent, IntPtr menu, IntPtr program, IntPtr data);
    [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr DefWindowProc(IntPtr window, int message, IntPtr a, IntPtr b);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string name, string title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SendNotifyMessage(IntPtr window, int message, IntPtr a, IntPtr b);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr SendMessageTimeout(IntPtr window, int message, IntPtr a, IntPtr b, int how, int wait, out IntPtr answer);
    [DllImport("user32.dll")] static extern bool ChangeWindowMessageFilterEx(IntPtr window, int message, int what, IntPtr info);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(uint process);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr window);
    [DllImport("user32.dll")] static extern IntPtr CopyIcon(IntPtr icon);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
}
