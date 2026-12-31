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
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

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
        if (IsHandleCreated && !quitting) BeginInvoke((Action)delegate { Place(); LoadPoster(); Invalidate(); if (dock != null) dock.ScreenChanged(); if (notch != null) notch.ScreenChanged(); });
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
        StartNotch();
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
        HideNotch();
        notchNews.Dispose();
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
                case "notch": SetNotch(value); break;
                case "notch?": Send("notchstate", NotchOn); break;
                case "notchon": SwitchNotch((bool)value); break;
                case "agenda": if (panel != null) panel.Send("agenda", value); break;
                case "reminders": reminders.Set(value); break;
                case "inbox?": inbox.Open(); break;
                case "inboxdone": inbox.Answer(value); break;
                case "tryreminder": Remind("Lab in 10 min", "2:00 pm to 3:00 pm, Room 204. This is only an example."); break;
                case "tint": TakeTint(value as string); break;
                case "poster":
                    var name = value as string ?? "";
                    if (name.EndsWith(".jpg") && LocalFile("/" + name) != null) 
                    {
                        if (File.Exists(posterFile) && File.ReadAllText(posterFile).Trim() == name) break;
                        File.WriteAllText(posterFile, name);
                        LoadPoster();
                        Invalidate();
                        if (dock != null && poster != null) dock.TakeColour(poster);
                        if (notch != null && poster != null) notch.TakeColour(poster);
                        WindowsWallpaper.Match();
                    }
                    break;
            }
        }
        catch (Exception x) { Program.Log("message failed " + x.Message); }
    }

    void TakeTint(string hex)
    {
        if (!Tint.Take(hex)) return;
        if (notch != null) notch.NewsChanged();
        if (dock != null) dock.TintChanged();
    }

    void Send(string type, object value)
    {
        if (web.CoreWebView2 != null) web.CoreWebView2.PostWebMessageAsJson(Json.Serialize(new Dictionary<string, object> { { "type", type }, { "value", value } }));
    }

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
