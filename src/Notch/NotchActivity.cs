// What is going on by itself: a recording, a call, a timer, and Claude. It shows beside the time and as short messages.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;

// A few words beside the time on the closed notch.
class NotchBadge
{
    public string Words;
    public Color Color;
    public bool Dot; // a red dot in front, as on a camera
}

partial class NotchPages
{
    public Action<NotchNotice> Say = delegate { };
    string matchday = "";
    DateTime looked = DateTime.MinValue, claudeLooked = DateTime.MinValue;

    public void LookAround()
    {
        if ((DateTime.Now - looked).TotalSeconds < 2) return;
        looked = DateTime.Now;
        if ((DateTime.Now - claudeLooked).TotalSeconds > 5) // goes through many files, so not as often
        {
            claudeLooked = DateTime.Now;
            claude.Look();
        }
        united.Look();
        TellMatchday();
        headphones.Look();
        if (call.Look()) Changed();
        if (call.On) sound.Read(); // whether you are muted shows beside the time
    }

    // Only when something about the match has changed.
    void TellMatchday()
    {
        var match = united.ForPage(DateTime.Now);
        string state = match == null ? "" : string.Join("|", match.Values);
        if (state == matchday) return;
        matchday = state;
        act.Matchday(match);
    }

    // Only one fits, so the one you would least like to forget wins.
    public NotchBadge Badge()
    {
        if (recorder.Running) return new NotchBadge { Words = Spent(recorder.Since), Color = NotchPen.Red, Dot = true };
        if (call.On)
        {
            bool muted = sound.Microphone != null && sound.Microphone.Muted;
            return new NotchBadge { Words = Spent(call.Since), Color = muted ? NotchPen.Red : NotchPen.White };
        }
        if (!news.TimerRunning)
        {
            var match = united.Live;
            return match == null ? null : new NotchBadge { Words = match.Score, Color = NotchPen.White };
        }
        return new NotchBadge { Words = NotchPage.Length(news.TimerEnd - DateTime.Now), Color = NotchPen.Mint };
    }

    void Tell(string title, string note, string glyph)
    {
        Say(new NotchNotice { Title = title, Note = note, Glyph = glyph });
    }

    static string Spent(DateTime since) { return NotchPage.Length(DateTime.Now - since); }

    void VideoSaved(string file)
    {
        if (file == null)
        {
            Say(new NotchNotice { Title = "The recording didn't work", Note = "Nothing was saved", Glyph = "\uE783" });
            return;
        }
        Say(new NotchNotice
        {
            Title = "Recording saved", Note = "In Videos, in the Desk folder", Glyph = "\uE714",
            Clicked = delegate { Process.Start("explorer.exe", "/select,\"" + file + "\""); },
        });
    }

    /* ---------- Claude ---------- */

    void ClaudeWants(ClaudeSession session)
    {
        if (ClaudeInFront()) return;
        bool asks = session.State == ClaudeState.Asking;
        news.Notices.RemoveAll(old => old.Glyph == ClaudeGlyph && old.Note == NameOf(session)); // only its newest state
        Say(new NotchNotice
        {
            Title = asks ? "Claude needs your answer" : "Claude is done",
            Note = NameOf(session), Glyph = ClaudeGlyph, Clicked = OpenClaude, Seen = ClaudeInFront,
        });
    }

    const string ClaudeGlyph = "\uE99A";
    static string NameOf(ClaudeSession session) { return session.Title.Length > 0 ? session.Title : session.Folder; }
    static bool ClaudeInFront() { return IsProgram(AppWindows.InFront(), "claude"); }

    static bool IsProgram(IntPtr window, string start)
    {
        if (window == IntPtr.Zero) return false;
        uint process;
        AppWindows.GetWindowThreadProcessId(window, out process);
        string name = Path.GetFileName(ProgramFinder.AppOf(process));
        return name.StartsWith(start, StringComparison.OrdinalIgnoreCase);
    }

    void OpenClaude() { BringForward("claude", @"shell:AppsFolder\Claude_pzs8sxrjxfjjc!Claude"); }
    void OpenDiscord() { BringForward("discord", call.Program); }

    // Its window when it has one. Starting it again also brings back one that is hidden in the tray.
    void BringForward(string start, string otherwise)
    {
        StepAside();
        var window = AppWindows.List().Find(one =>
            Path.GetFileName(one.Program).StartsWith(start, StringComparison.OrdinalIgnoreCase));
        if (window != null) AppWindows.Show(window.Handle);
        else if (otherwise.Length > 0) Launch(otherwise);
    }

    static void Launch(string app)
    {
        try { Process.Start(app); }
        catch (Exception problem) { Program.Log("notch open " + problem.Message); }
    }
}
