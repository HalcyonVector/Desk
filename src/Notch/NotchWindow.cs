// The notch on screen: what it shows now, the pointer, and the clicks. It never takes the keyboard.
using System;
using System.Drawing;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

class NotchActions
{
    public Action<string, object> TellPage;
    public Action OpenCalendar, TurnOff;
    public Action<object> Matchday = delegate { }; // the match the page dresses up for, or nothing
}

partial class NotchWindow : Form
{
    const int Room = 24; // around the open notch, for the swing past its size
    static readonly TimeSpan NoticeStays = TimeSpan.FromSeconds(12); // while you can see it
    static readonly TimeSpan NoticeWaits = TimeSpan.FromMinutes(10); // for you to come back, or for a film to end
    static readonly TimeSpan TrackStays = TimeSpan.FromSeconds(4);

    readonly NotchActions act;
    readonly NotchNews news;
    readonly NotchMotion motion = new NotchMotion();
    readonly NotchPresence presence = new NotchPresence();
    readonly Timer beat = new Timer { Interval = 150 };
    LayeredSurface surface;
    FrameClock clock;
    NotchPainter painter;
    NotchPages pages;
    float scale;
    bool open, hover, visible, stale, menuOpen, reading, started, closing;
    DateTime beatAt = DateTime.Now, readAt = DateTime.Now, trackSince = DateTime.MinValue, secondAt = DateTime.MinValue;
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
        AllowDrop = true;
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
        pages = new NotchPages(this, act, news)
        {
            Changed = delegate { Refresh(true); },
            StepAside = delegate { Close(true); },
            Say = Say,
        };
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
        if (news.Notices.Count > 0) return NotchFace.Notice;
        bool started = news.Track != null && DateTime.Now - trackSince < TrackStays;
        return started ? NotchFace.Track : NotchFace.Pill;
    }

    float PillExtra()
    {
        bool playing = news.Track != null && news.Track.Playing;
        return (playing ? 54 : 0) + (pages.Badge() != null ? playing ? 112 : 132 : 0);
    }

    // must: something it shows has changed, so it is drawn again even when nothing moves.
    void Refresh(bool must)
    {
        if (clock == null || closing) return;
        motion.AimPage(pages.Current);
        motion.Aim(Face(), PillExtra(), pages.Page.Height, hover, visible);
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
        var size = new Size(2 * (int)((NotchPage.Width / 2 + Room) * scale), (int)((NotchPages.Tallest + Room) * scale));
        var canvas = surface.Canvas(size); // empty when it is gone, so clicks reach what is behind
        if (!motion.Gone) painter.Draw(canvas, size.Width / 2, motion, news, pages, over);
        surface.ShowAt(new Point(ScreenArea.X + (ScreenArea.Width - size.Width) / 2, ScreenArea.Y));
    }

    /* ---------- time passing ---------- */

    void Beat()
    {
        if (closing) return;
        if (open && !menuOpen && ClickedElsewhere()) Close(false);
        if (DateTime.Now > closeAt && !hover) Close(false);
        CountNotices();
        pages.LookAround();
        var face = Face();
        bool wanted = presence.Wanted(Place, visible, menuOpen || face != NotchFace.Pill && face != NotchFace.Track);
        bool changed = wanted != visible || face != motion.Face;
        if (wanted && !visible) surface.Raise();
        visible = wanted;
        if (visible && !reading && Quiet && (DateTime.Now - readAt).TotalSeconds > (open ? 1 : 3)) ReadTrack();
        if (open && !Held && (DateTime.Now - secondAt).TotalSeconds > 1)
        {
            secondAt = DateTime.Now;
            pages.Page.EachSecond();
        }
        string now = Changing();
        bool different = visible && now != drawn;
        drawn = now;
        if (changed || different) Refresh(different);
    }

    // Only the newest is on screen. The pointer resting on it holds it, and so does nobody being there to read it.
    void CountNotices()
    {
        var passed = DateTime.Now - beatAt;
        beatAt = DateTime.Now;
        bool showing = visible && motion.Face == NotchFace.Notice && !menuOpen && !Place.Contains(Cursor.Position);
        if (showing && Presence.IsHere) news.Notices[news.Notices.Count - 1].Shown += passed;
        news.Notices.RemoveAll(notice =>
            notice.Shown > NoticeStays || DateTime.Now - notice.Since > NoticeWaits || notice.Seen());
    }

    // A player that was just told something gets a second before it is asked again.
    bool Quiet { get { return (DateTime.Now - pages.Music.Touched).TotalSeconds > 1; } }

    // The parts that change by themselves: the minute, the timer, and how far the track is.
    string Changing()
    {
        string minute = DateTime.Now.ToString("HHmm");
        if (open) return minute + "|" + pages.Page.Moving();
        bool playing = news.Track != null && news.Track.Playing;
        string track = playing ? Math.Floor(news.Track.Position / 5).ToString() : "";
        var badge = pages.Badge();
        return minute + "|" + (badge == null ? "" : badge.Words) + "|" + track;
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

    public void Say(NotchNotice notice)
    {
        if (news.Notices.Count >= 4) news.Notices.RemoveAt(0);
        news.Notices.Add(notice);
        AccessibleName = notice.Title + ". " + notice.Note;
        AccessibilityNotifyClients(AccessibleEvents.SystemAlert, -1);
        Program.Log("message shown in the notch");
        Beat();
        Refresh(true);
    }

    /* ---------- opening and closing ---------- */

    void Open()
    {
        open = true;
        trackSince = DateTime.MinValue;
        readAt = DateTime.MinValue; // look at the player right away
        Pressed(1); // forget the click that opened it
        over = null;
        pages.Open();
        motion.JumpToPage(pages.Current);
        Refresh(true);
    }

    void Close(bool stepAside)
    {
        open = false;
        closeAt = DateTime.MaxValue;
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

    /* ---------- messages and closing ---------- */

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x21) // clicked: don't come to the front
        {
            m.Result = (IntPtr)3;
            return;
        }
        if (m.Msg == NotchClipboard.Message && pages != null) pages.SomethingCopied();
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
        pages.Dispose();
        Close();
        Dispose();
    }
}
