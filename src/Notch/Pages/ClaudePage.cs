// What each Claude session is doing.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

class ClaudePage : NotchPage
{
    const int Most = 5;
    const float Row = 54;
    static readonly Color Amber = Color.FromArgb(255, 196, 112), AmberPanel = Color.FromArgb(240, 92, 68, 38);

    readonly ClaudeWatch watch;
    readonly Action open;

    public ClaudePage(ClaudeWatch watch, Action open)
    {
        this.watch = watch;
        this.open = open;
    }

    public override string Title { get { return "Claude"; } }
    public override string Glyph { get { return "\uE99A"; } }
    public override Color Accent { get { return Color.FromArgb(236, 152, 120); } }
    public override float Height { get { return Top + Math.Max(2, Shown().Count) * Row + 12; } }
    public override string Moving() { return DateTime.Now.ToString("HHmm"); }

    List<ClaudeSession> Shown() { return watch.Sessions.Take(Most).ToList(); }
    static RectangleF RowArea(int index) { return new RectangleF(Side, Top + index * Row, Width - 2 * Side, Row - 8); }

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
        var state = ClaudeWatch.StateOf(session);
        var color = ColorOf(pen, state);
        bool asks = state == ClaudeState.Asking; // the one that waits for you is the one that stands out
        pen.Fill(area, 12, asks ? AmberPanel : pen.IsOver(area) ? NotchPen.Soft : NotchPen.Faint);
        var badge = new RectangleF(area.X + 10, area.Y + 8, 30, 30);
        pen.Fill(badge, 15, Color.FromArgb(asks ? 255 : 46, color));
        pen.Write(GlyphFor(state), pen.Glyph, asks ? NotchPen.Dark : color, badge, NotchPen.Middle);
        string title = session.Title.Length > 0 ? session.Title : session.Folder;
        pen.Write(title, pen.Strong, NotchPen.White, area.X + 52, area.Y + 3, 300, 22);
        pen.Write(session.Folder, pen.Small, NotchPen.Quiet, area.X + 52, area.Y + 23, 300, 18);
        var side = new RectangleF(area.Right - 152, area.Y + 3, 140, 22);
        pen.Write(WordsFor(state), pen.Text, color, side, NotchPen.Right);
        side.Offset(0, 20);
        side.Height = 18;
        pen.Write(Ago(session.Since), pen.Small, NotchPen.Quiet, side, NotchPen.Right);
    }

    static Color ColorOf(NotchPen pen, ClaudeState state)
    {
        if (state == ClaudeState.Working) return pen.Accent;
        if (state == ClaudeState.Asking) return Amber;
        return state == ClaudeState.Done ? NotchPen.Mint : NotchPen.Quiet;
    }

    static string GlyphFor(ClaudeState state)
    {
        switch (state)
        {
            case ClaudeState.Working: return "\uE895";
            case ClaudeState.Asking: return "\uE897";
            case ClaudeState.Done: return "\uE73E";
            default: return "\uE71A";
        }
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
