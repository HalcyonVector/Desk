// Starts Desk, or switches on the one that is already running.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Windows.Forms;

static class Program
{
    public static readonly DateTime Started = Process.GetCurrentProcess().StartTime;
    public static readonly string Home = AppDomain.CurrentDomain.BaseDirectory;
    // Not next to the program: a long folder path breaks the page's database.
    public static string Data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Desk");

    public static bool Awake; // --awake: never rest, for testing
    static readonly StringBuilder marks = new StringBuilder();
    public static void Mark(string step) { lock (marks) marks.Append(" " + step + "=" + (DateTime.Now - Started).TotalSeconds.ToString("0.0") + "s"); }
    public static string Marks { get { lock (marks) return marks.ToString(); } }
    public static string StateFile { get { return Path.Combine(Data, "state.txt"); } }
    public static bool WantsOn { get { return !(File.Exists(StateFile) && File.ReadAllText(StateFile).Trim() == "off"); } }

    [STAThread]
    static void Main(string[] args)
    {
        if (args.Contains("--after-explorer")) Thread.Sleep(3000);
        Awake = args.Contains("--awake");
        int d = Array.IndexOf(args, "--data"); // a separate setup, for testing
        if (d >= 0 && d + 1 < args.Length) Data = Path.GetFullPath(args[d + 1]);
        int match = Array.IndexOf(args, "--match"); // --match on|off: the tray option, from a command
        if (match >= 0) { WindowsWallpaper.Turn(args[match + 1] == "on"); return; }
        int guard = Array.IndexOf(args, "--taskbar-guard"); // started by Desk itself: see WindowsTaskbar
        if (guard >= 0) { WindowsTaskbar.Guard(int.Parse(args[guard + 1])); return; }
        int record = Array.IndexOf(args, "--record"); // started by Desk itself: see RecorderLink
        if (record >= 0)
        {
            Environment.ExitCode = ScreenRecorder.Run(args[record + 1], args[record + 2], int.Parse(args[record + 3]));
            return;
        }
        bool first;
        string key = "Desk." + (uint)Data.ToLowerInvariant().GetHashCode();
        using (var turnOn = new EventWaitHandle(false, EventResetMode.AutoReset, key + ".on"))
        using (var one = new Mutex(true, key, out first))
        {
            if (!first) { turnOn.Set(); return; } // already running: opening Desk again switches it on
            Directory.CreateDirectory(Data);
            bool on = WantsOn;
            if (on) FirstPicture.Show(FirstPicture.FileIn(Data));
            int slow = Array.IndexOf(args, "--slow"); // pretend the rest takes this many seconds to load, for testing
            if (slow >= 0) Thread.Sleep(int.Parse(args[slow + 1]) * 1000);
            if (on) FirstPicture.WaitForDesktop();
            Start(turnOn);
        }
    }

    // On its own so the window and browser libraries load only when it is called, after the first picture.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Start(EventWaitHandle turnOn)
    {
        Mark("libraries");
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)12288;
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { Log("error " + e.Exception); };
        Application.Run(new Switch(turnOn));
    }

    public static void Log(string line)
    {
        try { File.AppendAllText(Path.Combine(Data, "desk.log"), DateTime.Now.ToString("s") + " " + line + Environment.NewLine); }
        catch (IOException) { }
    }
}
