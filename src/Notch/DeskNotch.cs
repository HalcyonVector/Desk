// Connects the notch to the desktop page: turning it on and off, and where reminders are shown.
using System;
using System.IO;

partial class DeskForm
{
    static readonly string NotchFile = Path.Combine(Program.Data, "notch.txt");
    readonly NotchNews notchNews = new NotchNews();
    NotchWindow notch;
    object matchday;

    public bool NotchOn { get { return notch != null; } }

    void StartNotch()
    {
        if (!File.Exists(NotchFile) || File.ReadAllText(NotchFile).Trim() != "off") ShowNotch();
    }

    public void SwitchNotch(bool on)
    {
        File.WriteAllText(NotchFile, on ? "on" : "off");
        if (on) ShowNotch();
        else HideNotch();
        Send("notchstate", on);
    }

    void ShowNotch()
    {
        if (notch != null) return;
        notchNews.Remember();
        notch = new NotchWindow(new NotchActions
        {
            TellPage = TellPage,
            OpenCalendar = OpenCalendar,
            Matchday = TakeMatch,
            TurnOff = delegate { BeginInvoke((Action)delegate { SwitchNotch(false); }); },
        }, notchNews);
        notch.Show();
        if (poster != null) notch.TakeColour(poster);
    }

    void HideNotch()
    {
        if (notch == null) return;
        var old = notch;
        notch = null;
        old.TakeDown();
        TakeMatch(null); // the notch is what follows the matches
    }

    // Kept, because the page can be ready later than the match.
    void TakeMatch(object match)
    {
        matchday = match;
        Send("match", matchday);
    }

    // The page's plan, timer or clock style changed.
    void SetNotch(object value)
    {
        notchNews.TakePlan(value);
        if (notch != null) notch.NewsChanged();
    }

    void Remind(string title, string note)
    {
        if (notch != null) notch.Say(new NotchNotice { Title = title, Note = note, Clicked = OpenCalendar });
        else ReminderCard.Pop(title, note, OpenCalendar);
    }
}
