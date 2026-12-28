// The dock on screen: it follows the pointer, the open windows and the clock. It never takes the keyboard.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

class DockWindow : Form
{
    const int Slow = 500, Quick = 100; // how often to look, in milliseconds: quickly only while waiting for the pointer

    readonly DockActions act;
    readonly DockApps apps;
    readonly DockPresence presence = new DockPresence();
    readonly Timer beat = new Timer { Interval = Slow }, settle = new Timer { Interval = 40 };
    readonly List<IntPtr> hooks = new List<IntPtr>();
    readonly Native.WinEventProc windowsChanged;
    readonly int shellMessage = RegisterWindowMessage("SHELLHOOK");

    DockStage stage;
    Point pressed;
    DockSlot dragFrom; // the icon that was pressed, which may turn into dragging it
    bool menuOpen, moved, closing, reading;
    string minute = "";
    DateTime statusRead = DateTime.MinValue, peekStarted = DateTime.MinValue;

    public DockWindow(DockActions act)
    {
        this.act = act;
        Text = "Desk dock";
        AccessibleRole = AccessibleRole.ToolBar;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        apps = new DockApps(delegate { Later(delegate { apps.Arrange(true); Rebuild(); }); });
        windowsChanged = delegate(IntPtr hook, uint what, IntPtr window, int part, int child, uint thread, uint time)
        {
            if (part == 0 && child == 0 && !closing) settle.Start();
        };
        settle.Tick += delegate { settle.Stop(); WindowsChanged(); };
        beat.Tick += delegate { Beat(); };
    }

    public bool TwentyFour { set { stage.TwentyFour = value; } }
    DockPointer Pointer { get { return stage.Pointer; } }
    DockStatus Status { get { return stage.Status; } }
    DockSlot SlotAt(Point screen) { return stage.Layout.At(stage.ToLayout(screen)); }

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get
        {
            var setup = base.CreateParams;
            setup.ExStyle |= 0x08000000 | 0x80 | 0x8 | Native.WS_EX_LAYERED; // no activation, no Alt+Tab, on top
            return setup;
        }
    }

    void Later(Action work)
    {
        try { if (!closing && IsHandleCreated) BeginInvoke(work); }
        catch (InvalidOperationException) { } // closed in between
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        stage = new DockStage(this);
        RegisterShellHookWindow(Handle); // tells when an app flashes
        // Foreground, minimized or restored, shown or hidden, and moved to or from another virtual desktop.
        foreach (uint what in new uint[] { 0x0003, 0x0016, 0x0017, 0x8002, 0x8003, 0x8017, 0x8018 })
            hooks.Add(Native.SetWinEventHook(what, what, IntPtr.Zero, windowsChanged, 0, 0, 0));
        ScreenChanged();
        Reload();
        beat.Start();
        WindowsTaskbar.KeepHidden();
    }

    /* ---------- what it shows ---------- */

    public void Reload()
    {
        try { apps.Load(); }
        catch (Exception problem) { Program.Log("dock setup " + problem.Message); }
        apps.Arrange(true);
        Rebuild();
    }

    public void ScreenChanged()
    {
        stage.ScreenChanged();
        if (stage.Layout != null) Rebuild();
    }

    public void TakeColour(Image wallpaper) { stage.TakeColour(wallpaper); }

    void Rebuild()
    {
        stage.Arrange(apps);
        Pointer.Over = menuOpen ? null : SlotAt(Cursor.Position);
        Pointer.Pressed = null;
        if (Pointer.Dragged != null) Pointer.Dragged = stage.Layout.Slots.Find(slot => slot.App == Pointer.Dragged.App);
        stage.Refresh();
    }

    void WindowsChanged()
    {
        var active = AppWindows.InFront();
        // Start, dialogs and small helper panels come and go without changing what you were doing.
        bool counts = DockPresence.IsDesktop(active) || AppWindows.BelongsOnTaskbar(active);
        if (!counts) active = Native.IsIconic(Status.Active) ? IntPtr.Zero : Status.Active;
        bool other = active != Status.Active;
        Status.Active = active;
        if (apps.Arrange(true)) Rebuild();
        else if (other) stage.Refresh();
        CheckShown();
    }

    /* ---------- time passing ---------- */

    void Beat()
    {
        if (closing) return;
        CheckTaskbar();
        CheckShown();
        string now = DateTime.Now.ToString("HHmm");
        if (now != minute)
        {
            minute = now;
            apps.Refresh();
            stage.Refresh();
        }
        if ((DateTime.Now - statusRead).TotalSeconds > 4 && !reading) ReadStatus();
    }

    void ReadStatus()
    {
        reading = true;
        ThreadPool.QueueUserWorkItem(delegate
        {
            bool changed = false;
            try { changed = Status.Read(); }
            catch (Exception problem) { Program.Log("dock status " + problem.Message); }
            Later(delegate
            {
                reading = false;
                statusRead = DateTime.Now;
                if (changed) stage.Refresh();
            });
        });
    }

    bool Peeking { get { return peekStarted != DateTime.MinValue; } }

    // Explorer shows its taskbar again now and then, such as after it restarts.
    void CheckTaskbar()
    {
        if (Peeking)
        {
            var screen = Screen.PrimaryScreen.Bounds;
            bool inUse = Cursor.Position.Y > screen.Bottom - 340 * stage.Scale;
            if (inUse || (DateTime.Now - peekStarted).TotalSeconds < 4) return;
            peekStarted = DateTime.MinValue;
        }
        WindowsTaskbar.KeepHidden();
    }

    void Peek()
    {
        peekStarted = DateTime.Now;
        CheckShown();
        WindowsTaskbar.Peek();
    }

    void CheckShown()
    {
        if (stage.Layout == null) return;
        bool inUse = menuOpen || Pointer.Dragged != null;
        bool want = !Peeking && (inUse || presence.Wanted(Status.Active, stage.Bar, stage.Shown, DockLayout.SlimRoom * stage.Scale));
        if (want) stage.MakeSlim(presence.Slim);
        beat.Interval = want && DockPresence.IsDesktop(Status.Active) ? Slow : Quick;
        if (want == stage.Shown) return;
        stage.Slide(want);
        if (!want) Hover(null);
    }

    /* ---------- the pointer ---------- */

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (dragFrom != null && Drag(stage.ToLayout(Cursor.Position).X)) return;
        Hover(SlotAt(Cursor.Position));
    }

    protected override void OnMouseLeave(EventArgs e) { Hover(null); }

    void Hover(DockSlot slot)
    {
        if (!stage.Shown) slot = null; // on its way out
        if (slot == Pointer.Over || menuOpen) return;
        Pointer.Over = slot;
        if (slot == null) Pointer.Pressed = null;
        stage.Refresh();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        pressed = stage.ToLayout(Cursor.Position);
        moved = false;
        var slot = stage.Layout.At(pressed);
        if (e.Button != MouseButtons.Left || slot == null || slot.Part != DockPart.App) return;
        if (slot.App.Kept) dragFrom = slot;
        Pointer.Pressed = slot;
        stage.Refresh();
    }

    // Gives true while an icon is being moved.
    bool Drag(int x)
    {
        if (!moved)
        {
            if (Math.Abs(x - pressed.X) < 6 * stage.Scale) return false;
            moved = true;
            Pointer.Dragged = stage.Layout.Slots.Find(slot => slot.App == dragFrom.App);
        }
        var dragged = Pointer.Dragged;
        if (dragged == null) return false; // the app was taken off the dock meanwhile
        Pointer.DragX = Math.Max(0, Math.Min(stage.Layout.Bar.Width, x));
        var target = stage.Layout.At(new Point(x, dragged.Area.Y + dragged.Area.Height / 2));
        if (target != null && target.App != null && target.App.Kept && target.App != dragged.App)
        {
            // Only past its middle, or two neighbours would keep trading places.
            bool past = target.Area.X > dragged.Area.X ? x > Middle(target) : x < Middle(target);
            if (past) apps.Move(dragged.App, apps.All.IndexOf(target.App));
        }
        Rebuild();
        return true;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        bool dropped = Pointer.Dragged != null;
        Pointer.Dragged = Pointer.Pressed = dragFrom = null;
        moved = false;
        if (dropped)
        {
            act.TellPage("order", apps.Order);
            Rebuild();
            return;
        }
        stage.Refresh();
        var at = stage.ToLayout(Cursor.Position);
        var slot = stage.Layout.At(at);
        if (slot != stage.Layout.At(pressed)) return;
        // These three open and close Windows' own panels themselves.
        var part = slot == null ? DockPart.Divider : slot.Part;
        bool opensPanel = part == DockPart.Start || part == DockPart.Status || part == DockPart.Clock;
        if (presence.Slim && !(opensPanel && e.Button == MouseButtons.Left)) AfterPanel(delegate { Use(e.Button, slot, at, true); });
        else Use(e.Button, slot, at, false);
    }

    // Windows keeps other windows behind Start while it is open, so it is closed first.
    void AfterPanel(Action then)
    {
        Keys.Press(Keys.Escape, 0);
        int looks = 0;
        var wait = new Timer { Interval = 30 };
        wait.Tick += delegate
        {
            if (!closing && ++looks < 12 && DockPresence.PanelInFront()) return;
            wait.Dispose();
            if (!closing) then();
        };
        wait.Start();
    }

    void Use(MouseButtons button, DockSlot slot, Point at, bool fromPanel)
    {
        var app = slot == null ? null : slot.App;
        if (button == MouseButtons.Right)
        {
            var menu = new DockMenu(act, stage.Scale);
            Open(app != null ? menu.ForApp(app) : menu.ForDock(), app != null ? Middle(slot) : at.X);
        }
        else if (button == MouseButtons.Middle && app != null) Launch(slot);
        else if (button == MouseButtons.Left && slot != null) Press(slot, fromPanel);
    }

    void Press(DockSlot slot, bool fromPanel)
    {
        switch (slot.Part)
        {
            case DockPart.Start: Keys.Press(Keys.Windows, 0); break;
            case DockPart.Add: act.TellPage("add", null); break;
            case DockPart.Settings: act.TellPage("settings", null); break;
            case DockPart.HiddenIcons: Peek(); break;
            case DockPart.Status: Keys.Press(Keys.Windows, (byte)'A'); break;
            case DockPart.Clock: Keys.Press(Keys.Windows, (byte)'N'); break;
            case DockPart.Desktop: Keys.Press(Keys.Windows, (byte)'D'); break;
            case DockPart.App: PressApp(slot, fromPanel); break;
        }
    }

    // Coming from Start you want to see the app, even if it was the one in use before.
    void PressApp(DockSlot slot, bool fromPanel)
    {
        var app = slot.App;
        if (app.Windows.Count == 0) Launch(slot);
        else if (app.Windows.Count > 1) Open(new DockMenu(act, stage.Scale).ForWindows(app), Middle(slot), presence.Dismiss);
        else if (!fromPanel && app.Windows[0].Handle == AppWindows.InFront()) AppWindows.Minimize(app.Windows[0].Handle);
        else
        {
            AppWindows.Show(app.Windows[0].Handle);
            presence.Dismiss(); // it goes once that window is in front, if they would overlap
        }
    }

    void Launch(DockSlot slot)
    {
        var app = slot.App;
        if (app.OnPage)
        {
            act.TellPage("open", app.Key);
            return;
        }
        string address = app.Url.Length > 0 ? app.Url : app.AppId.Length > 0 ? DockApps.LaunchUrl(app.AppId) : "";
        if (address.Length == 0) return;
        stage.Jump(slot);
        act.Open(address);
        presence.Dismiss();
        CheckShown();
    }

    static int Middle(DockSlot slot) { return slot.Area.X + slot.Area.Width / 2; }

    void Open(ContextMenuStrip menu, int middle, Action afterChoice = null)
    {
        menuOpen = true;
        Pointer.Over = null;
        stage.Refresh();
        var before = AppWindows.InFront();
        bool chosen = false;
        menu.ItemClicked += delegate { chosen = true; };
        menu.Closed += delegate
        {
            menuOpen = false;
            if (!chosen && AppWindows.InFront() == Handle) AppWindows.SetForegroundWindow(before);
            if (chosen && afterChoice != null) Later(afterChoice);
            Later(menu.Dispose);
        };
        // A menu closes when you click elsewhere only if its own program is in front.
        AppWindows.SetForegroundWindow(Handle);
        var at = new Point(stage.Bar.X + middle - menu.PreferredSize.Width / 2, stage.Bar.Y - stage.Layout.Px(8));
        menu.Show(at, ToolStripDropDownDirection.AboveRight);
    }

    /* ---------- messages and closing ---------- */

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == shellMessage && m.WParam.ToInt64() == 0x8006) // flashing
        {
            apps.Calls(m.LParam);
            settle.Start();
        }
        if (m.Msg == 0x21) // clicked: don't come to the front
        {
            m.Result = (IntPtr)3;
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!closing && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; // Alt+F4 while a menu is open
        base.OnFormClosing(e);
    }

    public void TakeDown()
    {
        closing = true;
        beat.Dispose();
        settle.Dispose();
        foreach (var hook in hooks) Native.UnhookWinEvent(hook);
        DeregisterShellHookWindow(Handle);
        stage.Dispose();
        Close();
        Dispose();
        WindowsTaskbar.Restore();
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
    [DllImport("user32.dll")] static extern bool RegisterShellHookWindow(IntPtr window);
    [DllImport("user32.dll")] static extern bool DeregisterShellHookWindow(IntPtr window);
}
