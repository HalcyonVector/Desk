// Desk: draws a web page as the Windows desktop, behind every other window.
// Written for the C# compiler that ships with Windows (C# 5).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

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

// The tray icon: click it to switch between Desk and the normal desktop. The choice is remembered.
class Switch : ApplicationContext
{
    readonly NotifyIcon tray = new NotifyIcon();
    readonly Control ui = new Control();
    DeskForm desk;

    public Switch(EventWaitHandle turnOn)
    {
        ui.CreateControl();
        var handle = ui.Handle; // makes BeginInvoke usable
        Set(Program.WantsOn); // before the tray icon, which can wait for the taskbar
        tray.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        var on = new ToolStripMenuItem("Desk is on", null, delegate { Flip(); });
        var match = new ToolStripMenuItem("Match the Windows wallpaper", null, delegate { WindowsWallpaper.Turn(!WindowsWallpaper.On); });
        var auto = new ToolStripMenuItem("Start when I sign in", null, delegate { Autostart.Change(!Autostart.Enabled()); if (desk != null) desk.SendAutostart(); });
        var reload = new ToolStripMenuItem("Reload", null, delegate { Set(false); Set(true); });
        var dock = new ToolStripMenuItem("Replace the Windows taskbar", null, delegate { if (desk != null) desk.SwitchDock(!desk.DockOn); });
        var menu = new ContextMenuStrip();
        menu.Items.AddRange(new ToolStripItem[] { on, dock, auto, match, reload, new ToolStripSeparator(), new ToolStripMenuItem("Exit", null, delegate { Exit(); }) });
        menu.Opening += delegate { on.Checked = desk != null; auto.Checked = Autostart.Enabled(); match.Checked = WindowsWallpaper.On; dock.Enabled = desk != null; dock.Checked = desk != null && desk.DockOn; reload.Enabled = desk != null; };
        tray.ContextMenuStrip = menu;
        tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Flip(); };
        ThreadPool.RegisterWaitForSingleObject(turnOn, delegate { ui.BeginInvoke((Action)delegate { Set(true); }); }, null, -1, false);
        tray.Visible = true;
        Program.Mark("tray");
    }

    void Flip() { bool on = desk == null; Set(on); if (!on) WindowsWallpaper.Restore(); }

    void Set(bool on)
    {
        if (on && desk == null)
        {
            desk = new DeskForm();
            desk.TurnOff += delegate { ui.BeginInvoke((Action)delegate { Set(false); WindowsWallpaper.Restore(); }); };
            desk.Lost += delegate { tray.Visible = false; };
            desk.Show();
        }
        else if (!on && desk != null)
        {
            var old = desk;
            desk = null;
            old.TakeDown();
        }
        tray.Text = desk != null ? "Desk is on. Click to turn it off" : "Desk is off. Click to turn it on";
        try { File.WriteAllText(Program.StateFile, desk != null ? "on" : "off"); } catch (IOException) { }
    }

    void Exit()
    {
        WindowsWallpaper.Restore();
        if (desk != null) { desk.TakeDown(); desk = null; } // the remembered choice stays as it was
        tray.Visible = false;
        ExitThread();
    }
}

partial class DeskForm : Form
{
    public event Action TurnOff = delegate { }, Lost = delegate { };
    readonly Reminders reminders;
    readonly Inbox inbox;
    readonly DateTime opened = DateTime.Now;
    const string Origin = "https://desk.example";
    const string PageUrl = Origin + "/newtab.html";
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 };

    readonly string pageDir = Path.Combine(Program.Home, "page");
    readonly WebView2 web = new WebView2();
    readonly System.Windows.Forms.Timer watch = new System.Windows.Forms.Timer { Interval = 1000 };
    readonly Native.WinEventProc winEvent;
    readonly List<IntPtr> hooks = new List<IntPtr>();
    readonly string posterFile = Path.Combine(Program.Data, "poster.txt");
    CoreWebView2Environment env;
    Bitmap poster;
    bool ready, covered, quitting;
    DateTime hiddenSince = DateTime.MaxValue;

    public DeskForm()
    {
        Text = "Desk";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Color.FromArgb(11, 26, 29);
        DoubleBuffered = true;
        Bounds = Screen.PrimaryScreen.WorkingArea;
        LoadPoster();
        reminders = new Reminders(Remind);
        inbox = new Inbox(delegate(object list) { Send("inbox", list); });

        web.DefaultBackgroundColor = Color.Transparent;
        web.Dock = DockStyle.Fill;
        Controls.Add(web);

        winEvent = delegate { if (IsHandleCreated && !quitting) BeginInvoke((Action)CheckCovered); };
        watch.Tick += delegate { CheckCovered(); };
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplay;
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += OnDisplay;
    }

    void OnDisplay(object s, EventArgs e)
    {
        if (IsHandleCreated && !quitting) BeginInvoke((Action)delegate { Place(); LoadPoster(); Invalidate(); if (dock != null) dock.ScreenChanged(); });
    }

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get { var p = base.CreateParams; p.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_LAYERED; return p; }
    }

    // Lives inside Progman, the window Win+D brings to the front, on top of the icon layer.
    void JoinDesktop()
    {
        var progman = Native.FindWindow("Progman", null);
        if (progman == IntPtr.Zero) { Program.Log("no desktop window found"); return; }
        long style = Native.GetWindowLongPtr(Handle, -16).ToInt64();
        Native.SetWindowLongPtr(Handle, -16, new IntPtr((style & ~0x80000000L) | 0x40000000L)); // popup to child
        Native.SetLayeredWindowAttributes(Handle, 0, 255, 2); // Progman has no surface of its own, so its children need one
        if (Native.SetParent(Handle, progman) == IntPtr.Zero) Program.Log("could not join the desktop: " + Marshal.GetLastWin32Error());
        Place();
    }

    void Place()
    {
        var area = Screen.PrimaryScreen.WorkingArea;
        var at = new Native.POINT { X = area.X, Y = area.Y };
        Native.ScreenToClient(Native.GetParent(Handle), ref at);
        Native.SetWindowPos(Handle, FirstPicture.Window, at.X, at.Y, area.Width, area.Height, 0x10); // top of the desktop's children, not activated
    }

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        JoinDesktop();
        Program.Mark("window");
        StartDock();
        foreach (uint ev in new uint[] { 0x0003, 0x0016, 0x0017 }) // foreground, minimize start / end
            hooks.Add(Native.SetWinEventHook(ev, ev, IntPtr.Zero, winEvent, 0, 0, 0));
        try { await StartWeb(); }
        catch (Exception x)
        {
            FirstPicture.Hide();
            if (quitting) return; // turned off while starting
            Program.Log("start failed " + x);
            MessageBox.Show("Desk could not start the page.\n\n" + x.Message, "Desk");
            TurnOff();
        }
    }

    protected override void WndProc(ref Message m)
    {
        // Explorer restarted and took its owned windows with it: start again once it is back.
        if (m.Msg == Native.WM_NCDESTROY && !quitting)
        {
            quitting = true;
            Program.Log("desktop window went away, restarting");
            Lost();
            Process.Start(Application.ExecutablePath, "--after-explorer --data \"" + Program.Data + "\"");
            Environment.Exit(0);
        }
        base.WndProc(ref m);
    }

    public void TakeDown()
    {
        if (quitting) return;
        quitting = true;
        FirstPicture.Hide();
        watch.Stop();
        HideDock();
        reminders.Dispose();
        inbox.Dispose();
        ReminderCard.CloseAll();
        foreach (var h in hooks) Native.UnhookWinEvent(h);
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplay;
        Microsoft.Win32.SystemEvents.UserPreferenceChanged -= OnDisplay;
        web.Dispose();
        Close();
        if (poster != null) poster.Dispose();
        Dispose();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!quitting && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; return; } // Alt+F4
        quitting = true;
        base.OnFormClosing(e);
    }

    /* ---------- the picture shown while the page loads ---------- */

    string WallpaperName() { return File.Exists(posterFile) ? File.ReadAllText(posterFile).Trim() : "assets/wallpaper-dusk.jpg"; }

    void LoadPoster()
    {
        try
        {
            var name = WallpaperName();
            var file = LocalFile("/" + name);
            if (file == null) return;
            if (LoadReadyPoster()) return;
            using (var src = Image.FromFile(file))
            {
                var next = new Bitmap(Width, Height, PixelFormat.Format24bppRgb);
                using (var g = Graphics.FromImage(next))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    float s = Math.Max((float)Width / src.Width, (float)Height / src.Height);
                    float w = src.Width * s, h = src.Height * s;
                    g.DrawImage(src, (Width - w) * .5f, (Height - h) * .42f, w, h); // same crop as .wall in styles.css
                }
                if (poster != null) poster.Dispose();
                poster = next;
            }
            poster.Save(FirstPicture.FileIn(Program.Data), ImageFormat.Bmp); // for FirstPicture next time
        }
        catch (Exception x) { Program.Log("poster " + x.Message); }
    }

    // The copy made last time, if the picture and the screen are still the same.
    bool LoadReadyPoster()
    {
        var made = FirstPicture.FileIn(Program.Data);
        try
        {
            if (!File.Exists(made) || File.Exists(posterFile) && File.GetLastWriteTimeUtc(posterFile) > File.GetLastWriteTimeUtc(made)) return false;
            using (var src = Image.FromFile(made))
            {
                if (src.Width != Width || src.Height != Height) return false;
                if (poster != null) poster.Dispose();
                poster = new Bitmap(src);
            }
            return true;
        }
        catch (Exception) { return false; } // damaged: make it again
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (poster == null) base.OnPaintBackground(e);
        else e.Graphics.DrawImage(poster, ClientRectangle);
    }

    /* ---------- page ---------- */

    async Task StartWeb()
    {
        var opt = new CoreWebView2EnvironmentOptions(
            // Drawing on the processor: the graphics driver alone adds about 400 MB, for a page that is still almost all the time.
            "--disable-gpu --disable-features=IntensiveWakeUpThrottling --renderer-process-limit=1");
        env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Program.Data, "webview"), opt);
        await web.EnsureCoreWebView2Async(env);
        Program.Mark("browser");
        var c = web.CoreWebView2;
        Protect(c, "/newtab.html");
        // Desk's own page asks for the location only after you pick "my location" or set two places.
        await c.Profile.SetPermissionStateAsync(CoreWebView2PermissionKind.Geolocation, Origin, CoreWebView2PermissionState.Allow);
        c.WebMessageReceived += OnMessage;
        c.ProcessFailed += delegate(object o, CoreWebView2ProcessFailedEventArgs e)
        {
            Program.Log("page process failed: " + e.ProcessFailedKind);
            if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited) BeginInvoke((Action)c.Reload);
        };
        c.Navigate(PageUrl);
    }

    // Keeps a browser view on one of Desk's own pages, which reach files and the internet only through Desk.
    void Protect(CoreWebView2 c, string page)
    {
        var s = c.Settings;
        s.AreDefaultContextMenusEnabled = false;
        s.AreBrowserAcceleratorKeysEnabled = false;
        s.AreDevToolsEnabled = false;
        s.IsStatusBarEnabled = false;
        s.IsZoomControlEnabled = false;
        s.IsPinchZoomEnabled = false;
        s.IsSwipeNavigationEnabled = false;
        s.IsGeneralAutofillEnabled = false;
        s.IsPasswordAutosaveEnabled = false;

        c.AddWebResourceRequestedFilter(Origin + "/*", CoreWebView2WebResourceContext.All);
        c.WebResourceRequested += OnRequest;
        c.NavigationStarting += delegate(object o, CoreWebView2NavigationStartingEventArgs e)
        {
            if (IsPage(e.Uri, page)) return;
            e.Cancel = true;
            if (e.IsUserInitiated) Open(e.Uri);
        };
        c.FrameNavigationStarting += delegate(object o, CoreWebView2NavigationStartingEventArgs e) { if (e.Uri != "about:blank") e.Cancel = true; };
        c.NewWindowRequested += delegate(object o, CoreWebView2NewWindowRequestedEventArgs e)
        {
            e.Handled = true;
            if (e.IsUserInitiated) Open(e.Uri);
        };
        c.DownloadStarting += delegate(object o, CoreWebView2DownloadStartingEventArgs e) { e.Cancel = true; };
    }

    static bool IsPage(string url, string page = "/newtab.html")
    {
        Uri u;
        return Uri.TryCreate(url, UriKind.Absolute, out u) && u.Scheme == "https" && u.Host == "desk.example" && u.AbsolutePath == page;
    }

    // Web links go to the default browser; /launch?id= starts an installed app.
    void Open(string url)
    {
        Uri u;
        if (!Uri.TryCreate(url, UriKind.Absolute, out u)) return;
        try
        {
            if (u.Host == "desk.example")
            {
                if (u.AbsolutePath != "/launch") return;
                var id = Query(u, "id");
                if (Apps.Valid(id)) Process.Start(new ProcessStartInfo("explorer.exe", "\"shell:AppsFolder\\" + id + "\"") { UseShellExecute = false });
            }
            else if (u.Scheme == "https" || u.Scheme == "http") Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception x) { Program.Log("open failed " + x.Message); }
    }

    static string Query(Uri u, string key)
    {
        foreach (var part in u.Query.TrimStart('?').Split('&'))
        {
            int i = part.IndexOf('=');
            if (i > 0 && part.Substring(0, i) == key) return Uri.UnescapeDataString(part.Substring(i + 1));
        }
        return "";
    }

    static readonly Dictionary<string, string> Mime = new Dictionary<string, string> {
        { ".html", "text/html; charset=utf-8" }, { ".js", "text/javascript; charset=utf-8" }, { ".css", "text/css; charset=utf-8" },
        { ".jpg", "image/jpeg" }, { ".png", "image/png" }, { ".webp", "image/webp" }, { ".svg", "image/svg+xml" }, { ".woff2", "font/woff2" } };

    string LocalFile(string path)
    {
        var root = Path.GetFullPath(pageDir) + "\\";
        var full = Path.GetFullPath(Path.Combine(root, Uri.UnescapeDataString(path).TrimStart('/').Replace('/', '\\')));
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(full) && Mime.ContainsKey(Path.GetExtension(full).ToLowerInvariant()) ? full : null;
    }

    CoreWebView2WebResourceResponse Reply(byte[] body, int code, string headers)
    {
        return env.CreateWebResourceResponse(new MemoryStream(body ?? new byte[0]), code, code == 200 ? "OK" : "Error", headers + "\r\nX-Content-Type-Options: nosniff");
    }

    async void OnRequest(object o, CoreWebView2WebResourceRequestedEventArgs e)
    {
        var u = new Uri(e.Request.Uri);
        if (u.AbsolutePath != "/__fetch" && u.AbsolutePath != "/__icon" && u.AbsolutePath != "/__photos" && u.AbsolutePath != "/__photodays" && u.AbsolutePath != "/__photo")
        {
            string file = null;
            try { file = LocalFile(u.AbsolutePath); } catch (ArgumentException) { }
            e.Response = file == null ? Reply(null, 404, "Content-Type: text/plain")
                : Reply(File.ReadAllBytes(file), 200, "Content-Type: " + Mime[Path.GetExtension(file).ToLowerInvariant()] + "\r\nCache-Control: no-cache");
            return;
        }
        // Only the page's own fetch() can add this header, so tags in the page can't reach these.
        if (!e.Request.Headers.Contains("X-Desk")) { e.Response = Reply(null, 403, "Content-Type: text/plain"); return; }
        var wait = e.GetDeferral();
        try
        {
            if (u.AbsolutePath == "/__icon")
            {
                var id = Query(u, "id");
                byte[] png = Apps.Valid(id) ? await Sta(delegate
                {
                    if (Query(u, "tile") == "1") return DockTile.Png(size => Apps.Icon(id, size)); // as on the dock
                    return Apps.Icon(id, Query(u, "small") == "1" ? 48 : 256);
                }) : null;
                e.Response = Reply(png, png == null ? 404 : 200, "Content-Type: image/png");
            }
            else if (u.AbsolutePath == "/__photos")
            {
                var all = await Task.Run(delegate { return Pictures.List(Query(u, "d")); });
                e.Response = Reply(System.Text.Encoding.UTF8.GetBytes(Json.Serialize(all)), 200, "Content-Type: application/json");
            }
            else if (u.AbsolutePath == "/__photodays")
            {
                var days = await Task.Run(delegate { return PictureDates.On(Query(u, "d"), int.Parse(Query(u, "m")), int.Parse(Query(u, "n"))); });
                e.Response = Reply(System.Text.Encoding.UTF8.GetBytes(Json.Serialize(days)), 200, "Content-Type: application/json");
            }
            else if (u.AbsolutePath == "/__photo")
                e.Response = Reply(await Pictures.Read(Query(u, "f"), int.Parse(Query(u, "w")), int.Parse(Query(u, "h"))), 200, "Content-Type: image/jpeg\r\nCache-Control: no-store");
            else
            {
                var r = await Task.Run(delegate { return Outside.Get(Query(u, "u")); });
                e.Response = Reply(r.Body, r.Code, "Content-Type: " + r.Type + "\r\nX-Final-Url: " + r.Url + "\r\nCache-Control: no-store");
            }
        }
        catch (Exception x)
        {
            Program.Log("request failed: " + x.GetBaseException().Message);
            e.Response = Reply(null, 502, "Content-Type: text/plain");
        }
        finally { wait.Complete(); }
    }

    // Windows shares its shell objects between threads, so two scans at once would break each other.
    static readonly object shellTurn = new object();
    static T OneAtATime<T>(Func<T> work) { lock (shellTurn) return work(); }

    public static Task<T> Sta<T>(Func<T> work)
    {
        var t = new TaskCompletionSource<T>();
        var th = new Thread((ThreadStart)delegate { try { t.SetResult(OneAtATime(work)); } catch (Exception x) { t.SetException(x); } });
        th.SetApartmentState(ApartmentState.STA);
        th.IsBackground = true;
        th.Start();
        return t.Task;
    }

    /* ---------- messages from the page ---------- */

    async void OnMessage(object o, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (!IsPage(e.Source)) return;
        try
        {
            var m = Json.Deserialize<Dictionary<string, object>>(e.WebMessageAsJson);
            object value;
            m.TryGetValue("value", out value);
            switch (m["type"] as string)
            {
                case "ready": OnReady(); break;
                case "apps": Send("apps", await Sta<object>(delegate { return Apps.List(); })); break;
                case "autostart?": Send("autostart", Autostart.Enabled()); break;
                case "autostart": Autostart.Change(value is bool && (bool)value); SendAutostart(); break;
                case "off": TurnOff(); break;
                case "stats": Send("stats", Laptop.Read()); break;
                case "media": Send("media", await Media.Now(value as string)); break;
                case "mediakey": { var press = value as Dictionary<string, object>; if (press != null) await Media.Press(press["app"] as string, press["key"] as string); break; }
                case "recent": Send("recent", await Sta<object>(delegate { return Recent.List(); })); break;
                case "openrecent": await Sta<object>(delegate { Recent.Open(value as string ?? ""); return null; }); break;
                case "pickfolders":
                    var picked = new string[0];
                    try { picked = await Pictures.Choose(); } finally { Send("folders", picked); }
                    break;
                case "pickfolder":
                    var one = new string[0];
                    try { one = await Pictures.Choose(true); } finally { Send("folder", one); }
                    break;
                case "openfolder": Send("openfolder", await Sta<object>(delegate { return Recent.OpenFolder(value as string ?? ""); })); break;
                case "timetable": Send("timetable", await TimetableReader.Read(value as string, this)); break;
                case "control": { var c = value as Dictionary<string, object>; if (c != null) Send("control", await LaptopControls.Set(c["what"] as string, c["to"] as string)); break; }
                case "dock": SetDock((Dictionary<string, object>)value); break;
                case "dock?": Send("dockstate", DockOn); break;
                case "dockon": SwitchDock((bool)value); break;
                case "agenda": if (panel != null) panel.Send("agenda", value); break;
                case "reminders": reminders.Set(value); break;
                case "inbox?": inbox.Open(); break;
                case "inboxdone": inbox.Answer(value); break;
                case "tryreminder": Remind("Lab in 10 min", "2:00 pm to 3:00 pm, Room 204. This is only an example."); break;
                case "poster":
                    var name = value as string ?? "";
                    if (name.EndsWith(".jpg") && LocalFile("/" + name) != null) 
                    {
                        if (File.Exists(posterFile) && File.ReadAllText(posterFile).Trim() == name) break;
                        File.WriteAllText(posterFile, name);
                        LoadPoster();
                        Invalidate();
                        if (dock != null && poster != null) dock.TakeColour(poster);
                        WindowsWallpaper.Match();
                    }
                    break;
            }
        }
        catch (Exception x) { Program.Log("message failed " + x.Message); }
    }

    void Send(string type, object value)
    {
        if (web.CoreWebView2 != null) web.CoreWebView2.PostWebMessageAsJson(Json.Serialize(new Dictionary<string, object> { { "type", type }, { "value", value } }));
    }

    void Remind(string title, string note) { ReminderCard.Pop(title, note, OpenCalendar); }

    // A clicked reminder: shows the desktop, then the calendar on it.
    void OpenCalendar()
    {
        ShowDesktop();
        Send("opencalendar", null);
    }

    public void SendAutostart() { Send("autostart", Autostart.Enabled()); }

    void OnReady()
    {
        if (ready) return;
        ready = true;
        var now = DateTime.Now;
        Program.Mark("ready");
        FirstPicture.Hide();
        string since = "";
        try
        {
            int session = Process.GetCurrentProcess().SessionId;
            var shell = Process.GetProcessesByName("explorer").Where(p => p.SessionId == session).Min(p => p.StartTime);
            since = " sinceExplorerStarted=" + (now - shell).TotalSeconds.ToString("0.0") + "s";
        }
        catch (Exception) { }
        Program.Log("ready in " + (now - opened).TotalMilliseconds.ToString("0") + "ms" + since + " steps:" + Program.Marks);
        watch.Start();
        if (DockOn) StartPanels();
        WindowsWallpaper.Match();
    }

    /* ---------- rest while something covers the desktop ---------- */

    void CheckCovered()
    {
        if (!ready || quitting) return;
        // Explorer can add its icon layer late, on top of Desk.
        var top = Native.GetWindow(Native.GetParent(Handle), 5);
        if (top != Handle && Native.ClassOf(top) == "SHELLDLL_DefView") Place();
        if (Program.Awake) return;
        bool now = Cover.IsCovered(RectangleToScreen(ClientRectangle));
        if (!now) hiddenSince = DateTime.MaxValue;
        else if (hiddenSince == DateTime.MaxValue) hiddenSince = DateTime.Now;
        if (now && !covered && (DateTime.Now - hiddenSince).TotalSeconds < 4) return; // wake at once, but rest only when it lasts
        if (now == covered) return;
        covered = now;
        Send("covered", covered); // the page goes quiet but stays drawn, so a wrong guess here can never empty the desktop
        web.CoreWebView2.MemoryUsageTargetLevel = covered ? CoreWebView2MemoryUsageTargetLevel.Low : CoreWebView2MemoryUsageTargetLevel.Normal;
    }
}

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
            if ((ex & (Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW)) != 0) return true; // overlays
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
}

// Fetches public https pages for the widgets: no cookies, no private addresses, size and time limits.
static class Outside
{
    public class Result { public byte[] Body; public int Code; public string Type, Url; }
    const int MaxBytes = 5 * 1024 * 1024;

    static void Check(Uri u)
    {
        if (u.Scheme != "https" || !u.IsDefaultPort) throw new InvalidOperationException("only https is allowed");
        foreach (var ip in Dns.GetHostAddresses(u.DnsSafeHost)) if (IsPrivate(ip)) throw new InvalidOperationException("private address");
    }

    static bool IsPrivate(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        if (IPAddress.IsLoopback(ip)) return true;
        var b = ip.GetAddressBytes();
        if (ip.AddressFamily == AddressFamily.InterNetworkV6) return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || (b[0] & 0xfe) == 0xfc || ip.Equals(IPAddress.IPv6Any);
        return b[0] == 0 || b[0] == 10 || b[0] == 127 || (b[0] == 172 && b[1] >= 16 && b[1] < 32) || (b[0] == 192 && b[1] == 168)
            || (b[0] == 169 && b[1] == 254) || (b[0] == 100 && b[1] >= 64 && b[1] < 128) || b[0] >= 224;
    }

    public static Result Get(string url)
    {
        var u = new Uri(url);
        for (int hop = 0; hop < 6; hop++)
        {
            Check(u);
            var q = (HttpWebRequest)WebRequest.Create(u);
            q.AllowAutoRedirect = false;
            q.Timeout = q.ReadWriteTimeout = 8000;
            q.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64)";
            q.Accept = "*/*";
            q.AutomaticDecompression = DecompressionMethods.GZip;
            HttpWebResponse r;
            try { r = (HttpWebResponse)q.GetResponse(); }
            catch (WebException x) { r = x.Response as HttpWebResponse; if (r == null) throw; }
            using (r)
            {
                int code = (int)r.StatusCode;
                if (code >= 300 && code < 400 && r.Headers["Location"] != null) { u = new Uri(u, r.Headers["Location"]); continue; }
                using (var s = r.GetResponseStream())
                using (var m = new MemoryStream())
                {
                    var buf = new byte[32768];
                    int n;
                    while ((n = s.Read(buf, 0, buf.Length)) > 0)
                    {
                        m.Write(buf, 0, n);
                        if (m.Length > MaxBytes) throw new InvalidOperationException("response too large");
                    }
                    var type = (r.ContentType ?? "").Replace("\r", "").Replace("\n", "");
                    return new Result { Body = m.ToArray(), Code = code, Type = type.Length > 0 ? type : "application/octet-stream", Url = u.AbsoluteUri };
                }
            }
        }
        throw new InvalidOperationException("too many redirects");
    }
}

// Everything in the Start menu's app list, with its icon.
static class Apps
{
    public static bool Valid(string id)
    {
        return !string.IsNullOrEmpty(id) && id.Length < 400 && id.IndexOfAny(new[] { '"', '\r', '\n', '\0' }) < 0 && !id.Contains("..")
            && id.IndexOf("://", StringComparison.Ordinal) < 0;
    }

    public static List<Dictionary<string, string>> List()
    {
        var list = new List<Dictionary<string, string>>();
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
        foreach (dynamic it in shell.NameSpace("shell:AppsFolder").Items())
        {
            string name = it.Name, id = it.Path;
            if (!Valid(id) || System.Text.RegularExpressions.Regex.IsMatch(name, @"uninstall|readme|release notes|documentation|website|\bmanual\b|\bhelp\b|\bfaq", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) continue;
            list.Add(new Dictionary<string, string> { { "name", name }, { "id", id } });
        }
        return list.OrderBy(a => a["name"], StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public static byte[] Icon(string id, int size) { return IconFrom("shell:AppsFolder\\" + id, size); }

    // source: an app in the Start menu's list, or the path of a program
    public static byte[] IconFrom(string source, int size)
    {
        Native.IShellItemImageFactory f;
        var iid = typeof(Native.IShellItemImageFactory).GUID;
        if (Native.SHCreateItemFromParsingName(source, IntPtr.Zero, ref iid, out f) != 0) return null;
        IntPtr hbm;
        if (f.GetImage(new Native.SIZE { cx = size, cy = size }, 4, out hbm) != 0) return null; // 4 = icon only
        IntPtr dc = Native.GetDC(IntPtr.Zero);
        try
        {
            var bi = new Native.BITMAPINFO { size = 40, width = size, height = -size, planes = 1, bits = 32 };
            using (var bmp = new Bitmap(size, size, PixelFormat.Format32bppPArgb))
            {
                var d = bmp.LockBits(new Rectangle(0, 0, size, size), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                Native.GetDIBits(dc, hbm, 0, (uint)size, d.Scan0, ref bi, 0);
                bmp.UnlockBits(d);
                using (var m = new MemoryStream()) { bmp.Save(m, ImageFormat.Png); return m.ToArray(); }
            }
        }
        finally { Native.ReleaseDC(IntPtr.Zero, dc); Native.DeleteObject(hbm); }
    }
}

// A sign-in task, because Windows holds back programs in the Startup folder.
static class Autostart
{
    const string Name = "Desk at sign-in";
    static dynamic Folder(out dynamic service)
    {
        service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
        service.Connect();
        return service.GetFolder("\\");
    }

    public static bool Enabled()
    {
        try { dynamic s; dynamic t = Folder(out s).GetTask(Name);
            return (bool)t.Enabled && string.Equals((string)t.Definition.Actions.Item(1).Path, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase); }
        catch (Exception) { return false; }
    }

    public static void Change(bool on)
    {
        try { Set(on); }
        catch (Exception x)
        {
            Program.Log("autostart failed " + x.Message);
            MessageBox.Show("Windows did not allow the startup change.\n\n" + x.Message, "Desk");
        }
    }

    static void Set(bool on)
    {
        dynamic s;
        dynamic folder = Folder(out s);
        if (!on) { if (Enabled()) folder.DeleteTask(Name, 0); return; }
        string user = System.Security.Principal.WindowsIdentity.GetCurrent().Name;
        dynamic t = s.NewTask(0);
        t.RegistrationInfo.Description = "Shows Desk as the desktop when you sign in.";
        t.Settings.DisallowStartIfOnBatteries = false;
        t.Settings.StopIfGoingOnBatteries = false;
        t.Settings.ExecutionTimeLimit = "PT0S";
        t.Settings.Priority = 4; // normal; tasks default to below normal
        dynamic trigger = t.Triggers.Create(9); // at sign-in
        trigger.UserId = user;
        dynamic action = t.Actions.Create(0);
        action.Path = Application.ExecutablePath;
        action.WorkingDirectory = Program.Home;
        folder.RegisterTaskDefinition(Name, t, 6, user, null, 3, null);
    }
}

static class Native
{
    public const int WS_EX_TOOLWINDOW = 0x80, WS_EX_TRANSPARENT = 0x20, WS_EX_LAYERED = 0x80000;
    public const int WM_NCDESTROY = 0x82;
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int cx, cy; }
    [StructLayout(LayoutKind.Sequential)] public struct BITMAPINFO { public int size, width, height; public short planes, bits; public int compression, sizeImage, xppm, yppm, used, important, colors; }
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    public delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int obj, int child, uint thread, uint time);
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr hbm); }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
    [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr SetParent(IntPtr h, IntPtr parent);
    [DllImport("user32.dll")] public static extern IntPtr GetParent(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint which);
    public static string ClassOf(IntPtr h) { var s = new StringBuilder(64); GetClassName(h, s, 64); return s.ToString(); }
    [DllImport("user32.dll")] public static extern bool ScreenToClient(IntPtr h, ref POINT p);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] public static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint a, uint b, IntPtr mod, WinEventProc p, uint pid, uint tid, uint flags);
    [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr h);
    [DllImport("gdi32.dll")] public static extern int GetDIBits(IntPtr dc, IntPtr bm, uint start, uint lines, IntPtr bits, ref BITMAPINFO bi, uint usage);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT v, int n);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SHCreateItemFromParsingName(string path, IntPtr bc, ref Guid iid, out IShellItemImageFactory f);
}
