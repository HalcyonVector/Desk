// What each Claude session is doing.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

class ClaudePage : NotchPage
{
    const int Most = 5;
    const float Row = 48;
    static readonly Color Amber = Color.FromArgb(255, 196, 112);

    readonly ClaudeWatch watch;
    readonly Action open;

    public ClaudePage(ClaudeWatch watch, Action open)
    {
        this.watch = watch;
        this.open = open;
    }

    public override string Title { get { return "Claude"; } }
    public override string Glyph { get { return "\uE99A"; } }
    public override float Height { get { return Top + Math.Max(2, Shown().Count) * Row + 12; } }
    public override string Moving() { return DateTime.Now.ToString("HHmm"); }

    List<ClaudeSession> Shown() { return watch.Sessions.Take(Most).ToList(); }
    static RectangleF RowArea(int index) { return new RectangleF(14, Top + index * Row, Width - 28, Row - 4); }

    public override void AddButtons(List<NotchButton> all)
    {
        for (int i = 0; i < Shown().Count; i++) Add(all, RowArea(i), open);
    }

    public override void Draw(NotchPen pen)
    {
        var shown = Shown();
        if (shown.Count == 0)
        {
            var first = new RectangleF(24, 84, 512, 24);
            pen.Write("No Claude sessions today", pen.Strong, NotchPen.White, first, NotchPen.Middle);
            string where = "Claude Code sessions on this laptop show here";
            pen.Write(where, pen.Small, NotchPen.Quiet, new RectangleF(24, 108, 512, 20), NotchPen.Middle);
        }
        for (int i = 0; i < shown.Count; i++) DrawRow(pen, shown[i], RowArea(i));
    }

    static void DrawRow(NotchPen pen, ClaudeSession session, RectangleF area)
    {
        if (pen.IsOver(area)) pen.Fill(area, 12, NotchPen.Faint);
        var state = ClaudeWatch.StateOf(session);
        var color = ColorOf(state);
        pen.Fill(new RectangleF(area.X + 12, area.Y + 17, 10, 10), 5, color);
        string title = session.Title.Length > 0 ? session.Title : session.Folder;
        pen.Write(title, pen.Strong, NotchPen.White, area.X + 34, area.Y + 2, 330, 22);
        pen.Write(session.Folder, pen.Small, NotchPen.Quiet, area.X + 34, area.Y + 22, 330, 18);
        var side = new RectangleF(area.Right - 152, area.Y + 2, 140, 22);
        pen.Write(WordsFor(state), pen.Text, color, side, NotchPen.Right);
        side.Offset(0, 20);
        pen.Write(Ago(session.Since), pen.Small, NotchPen.Quiet, side, NotchPen.Right);
    }

    static Color ColorOf(ClaudeState state)
    {
        if (state == ClaudeState.Working) return NotchPen.Mint;
        return state == ClaudeState.Asking ? Amber : NotchPen.Quiet;
    }

    static string WordsFor(ClaudeState state)
    {
        switch (state)
        {
            case ClaudeState.Working: return "Working";
            case ClaudeState.Asking: return "Needs your answer";
            case ClaudeState.Done: return "Done";
            default: return "Stopped";
        }
    }

    static string Ago(DateTime when)
    {
        int minutes = (int)(DateTime.Now - when).TotalMinutes;
        return minutes < 1 ? "just now" : minutes < 60 ? minutes + " min" : minutes / 60 + " h " + minutes % 60 + " min";
    }
}
