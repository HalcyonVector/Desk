// The open notch: a row of tabs over the page that is chosen.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;

partial class NotchPages : IDisposable
{
    public const int Count = 9;
    public const float Tallest = 352; // sound, with every row it can have
    const float TabStep = 31, TabSize = 29, Slide = 14; // how far a page slides in from the side
    const float FirstTab = (NotchPage.Width - (Count - 1) * TabStep - TabSize) / 2; // the row is centered
    public const int MusicTab = 0;
    const int DiscordTab = 5, RecordTab = 6;
    static readonly RectangleF Settings = new RectangleF(508, 10, 30, 28);

    public readonly MusicPage Music;
    public readonly ShelfPage Shelf;
    public readonly NotchShelf Files = new NotchShelf();
    public Action Changed = delegate { }, StepAside = delegate { };
    readonly NotchSound sound = new NotchSound();
    readonly NotchClipboard clipboard;
    readonly RecorderLink recorder;
    readonly DiscordCall call = new DiscordCall();
    readonly ClaudeWatch claude = new ClaudeWatch();
    readonly UnitedMatches united = new UnitedMatches();
    readonly HeadphoneWatch headphones = new HeadphoneWatch();
    readonly NotchPage[] pages;
    readonly NotchNews news;
    readonly NotchActions act;
    int current = -1, before;

    public NotchPages(System.Windows.Forms.Form window, NotchActions act, NotchNews news)
    {
        this.act = act;
        this.news = news;
        clipboard = new NotchClipboard(window.Handle);
        recorder = new RecorderLink(window) { Saved = VideoSaved };
        claude.Wants = ClaudeWants;
        Action aside = delegate { StepAside(); };
        Action changed = delegate { Changed(); };
        var lyrics = new Lyrics();
        Music = new MusicPage(news, sound, lyrics);
        Shelf = new ShelfPage(Files, aside);
        var day = new DayPage(news, new NotchActions
        {
            TellPage = act.TellPage,
            OpenCalendar = delegate
            {
                aside();
                act.OpenCalendar();
            },
        });
        pages = new NotchPage[]
        {
            Music, day, new MixerPage(sound), Shelf, new ClipboardPage(clipboard, aside),
            new DiscordPage(call, sound, OpenDiscord), new RecordPage(recorder, aside),
            new ClaudePage(claude, OpenClaude), new UnitedPage(united, news),
        };
        foreach (var page in pages) page.Changed = changed;
        sound.Changed = Files.Changed = clipboard.Changed = lyrics.Changed = recorder.Changed = changed;
        claude.Changed = united.Changed = changed;
        united.Say = delegate(string title, string note) { Tell(title, note, "\uE7C1"); };
        headphones.Say = delegate(string title, string note) { Tell(title, note, "\uE7F6"); };
        Files.Remember();
    }

    public int Current { get { return Math.Max(0, current); } }
    public NotchPage Page { get { return pages[Current]; } }
    public int IndexOf(NotchPage page) { return Array.IndexOf(pages, page); }
    public void SomethingCopied() { clipboard.Look(); }

    // It opens on what is going on, or else on the tab used last.
    public void Open()
    {
        if (recorder.Busy) current = RecordTab;
        else if (call.On) current = DiscordTab;
        if (current < 0) current = news.Track != null ? 0 : 1;
        before = current;
        Page.Opened();
    }

    public void Choose(int page)
    {
        if (page == current) return;
        before = Current;
        current = page;
        Page.Opened();
        Changed();
    }

    static RectangleF TabArea(int index) { return new RectangleF(FirstTab + index * TabStep, 9, TabSize, TabSize); }

    // What lies on top comes last.
    public NotchButton ButtonAt(PointF place)
    {
        var all = new List<NotchButton>();
        for (int i = 0; i < Count; i++)
        {
            int page = i;
            all.Add(new NotchButton { Area = TabArea(i), Click = delegate { Choose(page); } });
        }
        all.Add(new NotchButton { Area = Settings, Click = OpenSettings });
        Page.AddButtons(all);
        return all.FindLast(button => button.Area.Contains(place));
    }

    void OpenSettings()
    {
        StepAside();
        act.TellPage("settings", null);
    }

    public void Draw(NotchPen pen, NotchMotion motion)
    {
        float open = pen.Strength, left = pen.X;
        DrawTabs(pen, motion);
        for (int i = 0; i < Count; i++)
        {
            float shown = motion.PageShown(i);
            if (shown == 0) continue;
            int side = i == current ? Math.Sign(current - before) : Math.Sign(i - Current);
            pen.Strength = open * shown;
            pen.X = left + pen.At(new RectangleF(0, 0, Slide, 0)).Width * side * (1 - shown);
            pages[i].Draw(pen);
        }
        pen.Strength = open;
        pen.X = left;
    }

    // While the mark slides to another tab, its colour goes along.
    public Color AccentAt(float tab)
    {
        tab = Math.Max(0, Math.Min(Count - 1, tab));
        int before = (int)tab, after = Math.Min(Count - 1, before + 1);
        return NotchLight.Mix(pages[before].Accent, pages[after].Accent, tab - before);
    }

    void DrawTabs(NotchPen pen, NotchMotion motion)
    {
        pen.Write(Page.Title, pen.Strong, NotchPen.White, 24, 8, 128, 32);
        pen.Fill(new RectangleF(FirstTab - 4, 5, Count * TabStep + 6, TabSize + 8), 13, NotchPen.Faint);
        var mark = new RectangleF(FirstTab + motion.Tab * TabStep, 9, TabSize, TabSize);
        pen.Fill(mark, 9, pen.Accent);
        for (int i = 0; i < Count; i++)
        {
            var area = TabArea(i);
            bool chosen = Math.Abs(motion.Tab - i) < .5f;
            if (!chosen && pen.IsOver(area)) pen.Fill(area, 10, NotchPen.Soft);
            pen.Write(pages[i].Glyph, pen.Glyph, chosen ? NotchPen.Dark : NotchPen.Quiet, area, NotchPen.Middle);
        }
        string time = DateTime.Now.ToString(news.TwentyFour ? "HH:mm" : "h:mm tt", CultureInfo.InvariantCulture);
        pen.Write(time.ToLowerInvariant(), pen.Strong, NotchPen.White, new RectangleF(420, 8, 82, 32), NotchPen.Right);
        pen.IconButton(Settings, "\uE713", pen.Glyph, NotchPen.Quiet);
    }

    public void Dispose()
    {
        recorder.Dispose();
        sound.Dispose();
        Files.Dispose();
        clipboard.Dispose();
    }
}
