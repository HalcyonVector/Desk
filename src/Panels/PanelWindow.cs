// The window that Desk's Start, quick settings, tray icons and notifications open in, one at a time, above the dock.
// It is made once and hidden in between, so opening it never waits for a page to load.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

class PanelWindow : Form
{
    public const string Title = "Desk panel";
    const float ComeIn = .2f, GoAway = .12f; // seconds
    const float Unseen = .06f; // time for the page to be drawn before any of it shows
    const float Rise = 26, Gap = 10; // at 100%
    const int SameTap = 900; // milliseconds
    const int Arriving = 800; // milliseconds in which another window may still take the keyboard back

    readonly WebView2 web = new WebView2();
    readonly FrameClock clock;
    readonly Timer outside = new Timer { Interval = 50 };
    readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 };
    Rectangle place;
    IntPtr before; // the window you were using
    string pending, lost; // lost: the panel that closed because another window came forward
    int lostAt, openedAt;
    bool loaded, leaving, closing;
    float time;

    public Func<string, Size, Rectangle> PlaceFor; // where a panel of this size goes
    public Func<Dictionary<string, object>> Setup; // what every panel is told when it opens
    public Func<Rectangle> DockArea; // its buttons close the panel by themselves
    public Action OpenChanged = delegate { };
    public float DisplayScale = 1;

    public PanelWindow()
    {
        Text = Title;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        Opacity = 0;
        Bounds = new Rectangle(0, 0, 400, 400);
        web.Dock = DockStyle.Fill;
        Controls.Add(web);
        var handle = Handle; // exists from the start, so the page can load while it is hidden
        clock = new FrameClock(this, Frame);
        outside.Tick += delegate { LookOutside(); };
    }

    public string Kind { get; private set; }
    public bool IsOpen { get { return Kind != null; } }

    protected override CreateParams CreateParams
    {
        get
        {
            var setup = base.CreateParams;
            setup.ExStyle |= Native.WS_EX_TOOLWINDOW | 0x8; // not in Alt+Tab, on top
            return setup;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int round = 2, rim = 0x4A4A4A;
        DwmSetWindowAttribute(Handle, 33, ref round, 4);
        DwmSetWindowAttribute(Handle, 34, ref rim, 4);
    }

    public async Task<CoreWebView2> LoadPage(CoreWebView2Environment environment)
    {
        await web.EnsureCoreWebView2Async(environment);
        return web.CoreWebView2;
    }

    public void Tint(Color color) { BackColor = web.DefaultBackgroundColor = color; }

    public void Send(string type, object value)
    {
        if (closing || web.CoreWebView2 == null) return;
        var message = new Dictionary<string, object> { { "type", type }, { "value", value } };
        web.CoreWebView2.PostWebMessageAsJson(json.Serialize(message));
    }

    public Dictionary<string, object> Read(string message) { return json.Deserialize<Dictionary<string, object>>(message); }

    /* ---------- opening: the page builds the panel first and tells its size, then the window appears ---------- */

    public void PageLoaded()
    {
        loaded = true;
        if (pending != null) Ask(pending);
    }

    public void Toggle(string kind)
    {
        if (kind == Kind && !leaving) CloseUp(true);
        else Ask(kind);
    }

    // Windows opened its own panel of this kind. If that just closed Desk's, then you meant to close it.
    public void OpenInstead(string kind)
    {
        if (kind == lost && Environment.TickCount - lostAt < SameTap) lost = null;
        else Toggle(kind);
    }

    void Ask(string kind)
    {
        pending = kind;
        if (!loaded) return;
        var setup = Setup();
        setup["kind"] = kind;
        Send("panel", setup);
    }

    public void PageBuilt(string kind, Size size)
    {
        bool grown = kind == Kind && !leaving; // the open panel got taller or shorter
        if (kind != pending && !grown) return;
        place = PlaceFor(kind, size);
        if (grown)
        {
            Bounds = place;
            return;
        }
        pending = null;
        if (Kind == null) before = AppWindows.InFront();
        Kind = kind;
        leaving = false;
        time = DockStage.AnimationsOn() ? -Unseen : ComeIn - Unseen;
        Opacity = 0;
        Bounds = place;
        Pressed(1); // forget the click that opened it
        Pressed(2);
        openedAt = Environment.TickCount; // coming forward can already lose the keyboard again
        if (!Visible) Show();
        AppWindows.ComeForward(Handle);
        web.Focus();
        OpenChanged();
        outside.Start();
        clock.Start();
    }

    // back: return to the window you were using, unless you have already gone to another one.
    public void CloseUp(bool back)
    {
        pending = null;
        if (Kind == null || leaving) return;
        leaving = true;
        outside.Stop();
        time = DockStage.AnimationsOn() ? 0 : GoAway;
        Send("panel", null);
        if (back && before != IntPtr.Zero) AppWindows.SetForegroundWindow(before);
        clock.Start();
    }

    bool IsArriving { get { return Environment.TickCount - openedAt < Arriving; } }

    void LookOutside()
    {
        if (ClickedElsewhere()) CloseUp(false);
        else if (IsArriving && AppWindows.InFront() != Handle) AppWindows.ComeForward(Handle);
    }

    // Usually the panel closes because it loses the keyboard. This is for when Windows didn't let it have the keyboard.
    bool ClickedElsewhere()
    {
        if (AppWindows.InFront() == Handle) return false; // asked first: a click can only be asked about once
        bool clicked = Pressed(1) | Pressed(2); // both are asked, so neither is remembered
        return clicked && !Bounds.Contains(Cursor.Position) && !DockArea().Contains(Cursor.Position);
    }

    // Whether a mouse button has gone down since this was last asked.
    static bool Pressed(int button) { return (GetAsyncKeyState(button) & 0x8001) != 0; }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        // Taken by a closing panel of Windows', not by a click of yours: LookOutside gets it back.
        if (IsOpen && !leaving && IsArriving && !ClickedElsewhere()) return;
        if (Kind != null && !leaving)
        {
            lost = Kind;
            lostAt = Environment.TickCount;
        }
        CloseUp(false);
    }

    void Frame(float seconds)
    {
        time += seconds;
        float share = Math.Max(0, Math.Min(1, time / (leaving ? GoAway : ComeIn)));
        if (leaving) Opacity = 1 - share;
        else
        {
            float left = 1 - share;
            Opacity = Math.Min(1, share * 2);
            Location = new Point(place.X, place.Y + (int)Math.Round(left * left * left * Rise * DisplayScale));
        }
        if (share < 1) return;
        clock.Stop();
        if (!leaving) return;
        leaving = false;
        Kind = null;
        Hide();
        OpenChanged();
    }

    public static int GapAbove(float scale) { return (int)Math.Round(Gap * scale); }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!closing && e.CloseReason == CloseReason.UserClosing) // Alt+F4
        {
            e.Cancel = true;
            CloseUp(true);
        }
        base.OnFormClosing(e);
    }

    public void TakeDown()
    {
        closing = true;
        outside.Dispose();
        clock.Dispose();
        web.Dispose();
        Close();
        Dispose();
    }

    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int what, ref int value, int size);
}
