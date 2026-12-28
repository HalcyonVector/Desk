// The notch on screen: what it shows now, the pointer, and the clicks. It never takes the keyboard.
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

class NotchActions
{
    public Action<string, object> TellPage;
    public Action OpenCalendar, TurnOff;
}

class NotchWindow : Form
{
    const int Room = 24; // around the open notch, for the swing past its size
    static readonly TimeSpan NoticeStays = TimeSpan.FromSeconds(12), NoticeWaits = TimeSpan.FromMinutes(10);
    static readonly TimeSpan TrackStays = TimeSpan.FromSeconds(4);

    readonly NotchActions act;
    readonly NotchNews news;
    readonly NotchMotion motion = new NotchMotion();
    readonly NotchPresence presence = new NotchPresence();
    readonly Timer beat = new Timer { Interval = 150 };
    LayeredSurface surface;
    FrameClock clock;
    NotchPainter painter;
    NotchButton over;
    float scale;
    bool open, hover, visible, stale, menuOpen, reading, started, closing;
    DateTime readAt = DateTime.Now, trackSince = DateTime.MinValue;
    string drawn = "";
    // readAt starts now: asking Windows for the player can wait until the notch is on screen.

    public NotchWindow(NotchActions act, NotchNews news)
    {
        this.act = act;
        this.news = news;
        Text = "Desk notch";
        AccessibleRole = AccessibleRole.ToolBar;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        beat.Tick += delegate { Beat(); };
    }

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

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        surface = new LayeredSurface(Handle);
        clock = new FrameClock(this, Frame);
        ScreenChanged();
        beat.Start();
        Beat();
    }

    public void ScreenChanged()
    {
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
        if (painter != null) painter.Dispose();
        painter = new NotchPainter(scale);
        Refresh(true);
    }

    public void TakeColour(Image wallpaper)
    {
        painter.TakeColour(wallpaper);
        Refresh(true);
    }

    public void NewsChanged() { Refresh(true); }

    /* ---------- what it shows ---------- */

    static Rectangle ScreenArea { get { return Screen.PrimaryScreen.Bounds; } }

    // The part of the screen it covers now.
    Rectangle Place
    {
        get
        {
            int width = (int)(motion.Width * scale), height = (int)(motion.Height * scale);
            return new Rectangle(ScreenArea.X + (ScreenArea.Width - width) / 2, ScreenArea.Y, width, height);
        }
    }

    NotchFace Face()
    {
        if (open) return NotchFace.Open;
        if (news.Notices.Count > 0)
        {
            var newest = news.Notices[news.Notices.Count - 1];
            return hover || DateTime.Now - newest.Since < NoticeStays ? NotchFace.Notice : NotchFace.Waiting;
        }
        bool started = news.Track != null && DateTime.Now - trackSince < TrackStays;
        return started ? NotchFace.Track : NotchFace.Pill;
    }

    float PillExtra()
    {
        bool playing = news.Track != null && news.Track.Playing;
        return (playing ? 54 : 0) + (news.TimerRunning ? playing ? 72 : 100 : 0);
    }

    // must: something it shows has changed, so it is drawn again even when nothing moves.
    void Refresh(bool must)
    {
        if (clock == null || closing) return;
        motion.Aim(Face(), PillExtra(), hover, visible);
        stale |= must;
        if (!DockStage.AnimationsOn()) motion.Finish();
        clock.Start();
    }

    void Frame(float seconds)
    {
        bool moving = motion.Step(seconds);
        if (moving || stale) Draw();
        stale = false;
        if (!moving) clock.Stop();
    }

    void Draw()
    {
        var largest = NotchMotion.SizeOf(NotchFace.Open);
        var size = new Size(2 * (int)((largest.Width / 2 + Room) * scale), (int)((largest.Height + Room) * scale));
        var canvas = surface.Canvas(size); // empty when it is gone, so clicks reach what is behind
        if (!motion.Gone) painter.Draw(canvas, size.Width / 2, motion, news, over);
        surface.ShowAt(new Point(ScreenArea.X + (ScreenArea.Width - size.Width) / 2, ScreenArea.Y));
    }

    /* ---------- time passing ---------- */

    void Beat()
    {
        if (closing) return;
        if (open && !menuOpen && ClickedElsewhere()) Close(false);
        news.Notices.RemoveAll(notice => DateTime.Now - notice.Since > NoticeWaits);
        var face = Face();
        bool wanted = presence.Wanted(Place, visible, menuOpen || face != NotchFace.Pill && face != NotchFace.Track);
        bool changed = wanted != visible || face != motion.Face;
        visible = wanted;
        if (visible && !reading && (DateTime.Now - readAt).TotalSeconds > (open ? 1 : 3)) ReadTrack();
        string now = Changing();
        bool different = visible && now != drawn;
        drawn = now;
        if (changed || different) Refresh(different);
    }

    // The parts that change by themselves: the minute, the timer, and how far the track is.
    string Changing()
    {
        bool playing = news.Track != null && news.Track.Playing;
        double step = open ? 1 : 5;
        string track = playing ? Math.Floor(news.Track.Position / step).ToString() : "";
        string timer = news.TimerRunning ? Math.Ceiling((news.TimerEnd - DateTime.Now).TotalSeconds).ToString() : "";
        return DateTime.Now.ToString("HHmm") + "|" + timer + "|" + track;
    }

    async void ReadTrack()
    {
        reading = true;
        try
        {
            string before = Playing();
            bool other = await news.ReadTrack();
            if (closing) return;
            if (other && started && news.Track.Playing && !open) trackSince = DateTime.Now;
            started = true; // what was already playing when the notch arrived is not news
            if (other || before != Playing()) Refresh(true);
            if (other && await news.FindIcon() && !closing) Refresh(true);
        }
        catch (Exception problem) { Program.Log("notch track " + problem.Message); }
        finally
        {
            reading = false;
            readAt = DateTime.Now;
        }
    }

    string Playing() { return news.Track == null ? "" : news.Track.Key + news.Track.Playing; }

    /* ---------- reminders ---------- */

    public void Say(string title, string note, Action clicked)
    {
        if (news.Notices.Count >= 4) news.Notices.RemoveAt(0);
        news.Notices.Add(new NotchNotice { Title = title, Note = note, Clicked = clicked });
        AccessibleName = title + ". " + note;
        AccessibilityNotifyClients(AccessibleEvents.SystemAlert, -1);
        Program.Log("reminder shown in the notch");
        Beat();
        Refresh(true);
    }

    /* ---------- the pointer ---------- */

    // The place on the notch, in units at 100%.
    PointF OnNotch()
    {
        var pointer = Cursor.Position;
        return new PointF((pointer.X - Place.X) / scale, (pointer.Y - Place.Y) / scale);
    }

    NotchButton ButtonHere()
    {
        var place = OnNotch();
        if (open) return NotchButtons.For(news).Find(button => button.Area.Contains(place));
        bool dismiss = motion.Face == NotchFace.Notice && NotchButtons.Dismiss.Area.Contains(place);
        return dismiss ? NotchButtons.Dismiss : null;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var before = over;
        bool was = hover;
        hover = true;
        over = ButtonHere();
        Cursor = open && over == null ? Cursors.Default : Cursors.Hand;
        bool same = before == null ? over == null : over != null && before.Area == over.Area;
        if (!same || !was) Refresh(true);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        hover = false;
        over = null;
        Refresh(true);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right) OpenMenu();
        else if (e.Button != MouseButtons.Left) return;
        else if (open) Press(ButtonHere());
        else if (news.Notices.Count > 0) AnswerNotice(ButtonHere() == null);
        else Open();
    }

    void Open()
    {
        open = true;
        trackSince = DateTime.MinValue;
        readAt = DateTime.MinValue; // look at the player right away
        Pressed(1); // forget the click that opened it
        over = null;
        Refresh(true);
    }

    void Close(bool stepAside)
    {
        open = false;
        over = null;
        if (stepAside) presence.Dismiss();
        Refresh(true);
    }

    void AnswerNotice(bool follow)
    {
        var notice = news.Notices[news.Notices.Count - 1];
        news.Notices.Remove(notice);
        over = null;
        if (follow && notice.Clicked != null) notice.Clicked();
        Refresh(true);
    }

    async void Press(NotchButton button)
    {
        if (button == null) return;
        switch (button.Part)
        {
            case NotchPart.Timer: act.TellPage("timer", button.Minutes); return;
            case NotchPart.StopTimer: act.TellPage("timer", 0); return;
            case NotchPart.Plan:
                Close(true);
                act.OpenCalendar();
                return;
        }
        var track = news.Track;
        if (track == null) return;
        string key = button.Part == NotchPart.Previous ? "prev" : button.Part == NotchPart.Next ? "next" : "toggle";
        if (button.Part == NotchPart.Line)
        {
            float share = Math.Max(0, Math.Min(1, (OnNotch().X - NotchButtons.Line.X) / NotchButtons.Line.Width));
            track.At = share * track.Length;
            track.ReadAt = DateTime.Now;
            key = "seek " + track.At.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        }
        else if (key == "toggle") // shown at once: some players take a moment to say so
        {
            track.At = track.Position;
            track.ReadAt = DateTime.Now;
            track.Playing = !track.Playing;
        }
        readAt = DateTime.Now; // give the player a second before asking it again
        Refresh(true);
        try { await Media.Press(track.App, key); }
        catch (Exception problem) { Program.Log("notch press " + problem.Message); }
    }

    void OpenMenu()
    {
        menuOpen = true;
        var before = AppWindows.InFront();
        var menu = new DockMenu(null, scale).ForNotch(act);
        menu.Closed += delegate
        {
            menuOpen = false;
            Pressed(1);
            if (AppWindows.InFront() == Handle) AppWindows.SetForegroundWindow(before);
            BeginInvoke((Action)menu.Dispose);
        };
        AppWindows.SetForegroundWindow(Handle); // or the menu would stay when you click elsewhere
        menu.Show(new Point(Cursor.Position.X, Place.Bottom + (int)(6 * scale)), ToolStripDropDownDirection.BelowRight);
    }

    bool ClickedElsewhere() { return (Pressed(1) || Pressed(2)) && !Place.Contains(Cursor.Position); }

    // Whether a mouse button has gone down since this was last asked.
    static bool Pressed(int button) { return (GetAsyncKeyState(button) & 0x8001) != 0; }

    /* ---------- messages and closing ---------- */

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x21) // clicked: don't come to the front
        {
            m.Result = (IntPtr)3;
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!closing && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; // Alt+F4 while the menu is open
        base.OnFormClosing(e);
    }

    public void TakeDown()
    {
        closing = true;
        beat.Dispose();
        clock.Dispose();
        surface.Dispose();
        painter.Dispose();
        Close();
        Dispose();
    }

    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
}
