// Hides the Windows taskbar while Desk's dock stands in for it, and always brings it back.
using System;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

static class WindowsTaskbar
{
    const int HidesItself = 1;

    // Holds the taskbar's own setting while it is hidden. If this file is there and Desk isn't, something went wrong.
    static string NoteFile { get { return Path.Combine(Program.Data, "taskbar-hidden.txt"); } }
    static IntPtr Bar { get { return TrayIcons.Explorers(); } }

    public static bool IsShowing { get { return Bar != IntPtr.Zero && Native.IsWindowVisible(Bar); } }

    static readonly int Self = Process.GetCurrentProcess().Id;
    static bool guarded;

    public static void KeepHidden()
    {
        if (Bar == IntPtr.Zero) return; // Explorer is still starting, or restarting
        if (IsShowing || !guarded) OneAtATime(Hide);
    }

    static void Hide()
    {
        // A note left by a Desk that ended badly still has the right setting, so only its owner changes.
        int setting, owner;
        if (!ReadNote(out setting, out owner)) setting = GetSetting();
        File.WriteAllText(NoteFile, setting + " " + Self);
        if (!guarded) StartGuard();
        guarded = true;
        // A taskbar that hides itself takes no room, so windows can use the whole screen.
        if (GetSetting() != HidesItself) SetSetting(HidesItself);
        ShowWindow(Bar, 0);
    }

    public static void Restore() { OneAtATime(BringBack); }

    static void BringBack()
    {
        int setting, owner;
        if (!ReadNote(out setting, out owner)) return;
        ShowWindow(Bar, 5);
        SetSetting(setting);
        File.Delete(NoteFile);
    }

    static bool ReadNote(out int setting, out int owner)
    {
        setting = owner = 0;
        if (!File.Exists(NoteFile)) return false;
        var parts = File.ReadAllText(NoteFile).Split(' ');
        return parts.Length == 2 && int.TryParse(parts[0], out setting) && int.TryParse(parts[1], out owner);
    }

    // Desk and its guard never change the taskbar at the same moment.
    static void OneAtATime(Action work)
    {
        using (var turn = new Mutex(false, "Desk.taskbar"))
        {
            try { turn.WaitOne(3000); }
            catch (AbandonedMutexException) { } // the other one ended while holding it, so it is ours now
            try { work(); }
            finally { turn.ReleaseMutex(); }
        }
    }

    // The real taskbar for a moment, for the small icons only it can show.
    public static void Peek()
    {
        ShowWindow(Bar, 5);
        AppWindows.SetForegroundWindow(Bar);
        Keys.Press(Keys.Windows, 0x42);
    }

    // Straight to Explorer's own taskbar. The usual way asks the topmost window of its kind, which is Desk's stand-in.
    public static void MinimizeAll()
    {
        const int Command = 0x111, MinimizeEverything = 419;
        PostMessage(Bar, Command, (IntPtr)MinimizeEverything, IntPtr.Zero);
    }

    /* ---------- the guard: a second, tiny Desk.exe that waits for the first one to end ---------- */

    static void StartGuard()
    {
        string command = string.Format("\"{0}\" --data \"{1}\" --taskbar-guard {2}",
            Application.ExecutablePath, Program.Data, Self);
        // Started by Windows and not by Desk, so ending Desk's sign-in task can't end the guard with it.
        ThreadPool.QueueUserWorkItem(delegate
        {
            try
            {
                using (var starter = new ManagementClass("Win32_Process"))
                    starter.InvokeMethod("Create", new object[] { command, null, null, 0 });
            }
            catch (Exception problem) { Program.Log("taskbar guard " + problem.Message); }
        });
    }

    public static void Guard(int desk)
    {
        try { using (var process = Process.GetProcessById(desk)) process.WaitForExit(); }
        catch (ArgumentException) { } // already gone
        for (int i = 0; i < 100 && Bar == IntPtr.Zero; i++) Thread.Sleep(100);
        OneAtATime(delegate
        {
            // A Desk that has started again since then hides the taskbar itself, and has its own guard.
            int setting, owner;
            if (!ReadNote(out setting, out owner) || owner != desk) return;
            BringBack();
            Program.Log("the guard brought the Windows taskbar back");
        });
    }

    /* ---------- Windows' own switch for a taskbar that hides itself ---------- */

    static int GetSetting()
    {
        var data = new AppBarData { Size = Marshal.SizeOf(typeof(AppBarData)) };
        return (int)SHAppBarMessage(4, ref data);
    }

    static void SetSetting(int value)
    {
        var data = new AppBarData { Size = Marshal.SizeOf(typeof(AppBarData)), Handle = Bar, Value = (IntPtr)value };
        SHAppBarMessage(10, ref data);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct AppBarData { public int Size; public IntPtr Handle; public int Message, Edge; public Native.RECT Area; public IntPtr Value; }
    [DllImport("shell32.dll")] static extern IntPtr SHAppBarMessage(int message, ref AppBarData data);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr handle, int how);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr handle, int message, IntPtr a, IntPtr b);
}

static class Keys
{
    public const byte Windows = 0x5B;

    // Presses a shortcut such as Windows+A. A second key of 0 presses the first one alone.
    public static void Press(byte held, byte key)
    {
        keybd_event(held, 0, 0, IntPtr.Zero);
        if (key != 0)
        {
            keybd_event(key, 0, 0, IntPtr.Zero);
            keybd_event(key, 0, 2, IntPtr.Zero);
        }
        keybd_event(held, 0, 2, IntPtr.Zero);
    }

    [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, int flags, IntPtr extra);
}
