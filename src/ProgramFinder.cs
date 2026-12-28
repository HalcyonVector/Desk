// Which program a process belongs to, for showing its name and icon.
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

static class ProgramFinder
{
    const int LimitedLook = 0x1000, Processes = 2;

    // The path of the app a process works for, or "" when Windows doesn't say.
    // Many apps, such as WhatsApp, play their sound through a WebView2 process, so the app that started it is named.
    public static string AppOf(uint process)
    {
        string path = PathOf(process);
        for (int up = 0; up < 4 && path.EndsWith("msedgewebview2.exe", StringComparison.OrdinalIgnoreCase); up++)
        {
            process = ParentOf(process);
            string parent = PathOf(process);
            if (parent.Length == 0) break;
            path = parent;
        }
        return path;
    }

    public static string NameOf(string path)
    {
        try
        {
            string said = FileVersionInfo.GetVersionInfo(path).FileDescription;
            if (!string.IsNullOrWhiteSpace(said)) return said.Trim();
        }
        catch (Exception problem)
        {
            Program.Log("name of " + Path.GetFileName(path) + ": " + problem.Message);
        }
        return Path.GetFileNameWithoutExtension(path);
    }

    static string PathOf(uint process)
    {
        IntPtr open = OpenProcess(LimitedLook, false, process);
        if (open == IntPtr.Zero) return "";
        var path = new StringBuilder(1024);
        int length = path.Capacity;
        bool found = QueryFullProcessImageName(open, 0, path, ref length);
        CloseHandle(open);
        return found ? path.ToString() : "";
    }

    static uint ParentOf(uint process)
    {
        IntPtr all = CreateToolhelp32Snapshot(Processes, 0);
        var entry = new ProcessEntry { Size = Marshal.SizeOf(typeof(ProcessEntry)) };
        uint parent = 0;
        for (bool more = Process32First(all, ref entry); more && parent == 0; more = Process32Next(all, ref entry))
        {
            if (entry.Id == process) parent = entry.Parent;
        }
        CloseHandle(all);
        return parent;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct ProcessEntry
    {
        public int Size, Used;
        public uint Id;
        public IntPtr Heap;
        public uint Module, Threads, Parent;
        public int Priority, Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name;
    }

    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int access, bool inherit, uint process);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder path, ref int length);
    [DllImport("kernel32.dll")] static extern IntPtr CreateToolhelp32Snapshot(int what, uint process);
    [DllImport("kernel32.dll", EntryPoint = "Process32FirstW", CharSet = CharSet.Unicode)]
    static extern bool Process32First(IntPtr all, ref ProcessEntry entry);
    [DllImport("kernel32.dll", EntryPoint = "Process32NextW", CharSet = CharSet.Unicode)]
    static extern bool Process32Next(IntPtr all, ref ProcessEntry entry);
}
