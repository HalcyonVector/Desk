// Manchester United: the match being played or the next one, the last five results, and what comes after.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;

class UnitedPage : NotchPage
{
    static readonly CultureInfo English = CultureInfo.InvariantCulture;
    static readonly RectangleF Match = new RectangleF(24, 58, 288, 162), Bell = new RectangleF(330, 190, 128, 30);
    static readonly RectangleF Circle = new RectangleF(208, 95, 88, 88);
    static readonly Color Grass = Color.FromArgb(158, 24, 32), Chalk = Color.FromArgb(96, 255, 255, 255);
    static readonly Color Cream = Color.FromArgb(255, 226, 214);
    static readonly Color Won = Color.FromArgb(118, 214, 152), Drawn = Color.FromArgb(196, 200, 206);

    readonly UnitedMatches matches;
    readonly NotchNews news;

    public UnitedPage(UnitedMatches matches, NotchNews news)
    {
        this.matches = matches;
        this.news = news;
    }

    public override string Title { get { return "United"; } }
    public override string Glyph { get { return "\uE7C1"; } }
    public override float Height { get { return 240; } }
    public override Color Accent { get { return Color.FromArgb(255, 116, 102); } }

    public override string Moving()
    {
        var next = matches.Coming.FirstOrDefault();
        if (matches.Live != null || next == null) return "";
        string count, unit;
        Countdown(next.Start, out count, out unit);
        return count + unit;
    }

    public override void AddButtons(List<NotchButton> all) { Add(all, Bell, matches.SwitchTelling); }

    public override void Draw(NotchPen pen)
    {
        pen.Chip(Bell, matches.Tells ? "Goal alerts on" : "Goal alerts off", false);
        if (!matches.Any)
        {
            string why = matches.Failed ? "The scores can't be reached right now" : "Getting the matches...";
            pen.Write(why, pen.Text, NotchPen.Quiet, 24, 58, 380, 24);
            return;
        }
        DrawMatch(pen);
        DrawForm(pen);
        DrawComing(pen);
    }

    void DrawMatch(NotchPen pen)
    {
        DrawPitch(pen);
        var live = matches.Live;
        var match = live ?? matches.Coming.FirstOrDefault();
        if (match == null)
        {
            pen.Write("No match planned", pen.Large, NotchPen.White, 40, 124, 170, 30);
            return;
        }
        pen.Write(live != null ? "Playing now" : "Next match", pen.Strong, Cream, 40, 68, 160, 22);
        DrawSide(pen, match, true, 94);
        DrawSide(pen, match, false, 122);
        string when = match.Start.ToString(news.TwentyFour ? "ddd d MMM, HH:mm" : "ddd d MMM, h:mm tt", English);
        pen.Write(live != null ? match.League : when, pen.Text, NotchPen.White, 40, 162, 160, 20);
        pen.Write(match.Venue, pen.Small, Cream, 40, 182, 160, 20);
        DrawCentre(pen, match);
    }

    // A pitch seen from above, in red: stripes from the mower, the halfway line and the centre circle.
    static void DrawPitch(NotchPen pen)
    {
        pen.Fill(Match, 16, Grass);
        float stripe = Match.Width / 8;
        for (int i = 1; i < 7; i += 2)
            pen.Fill(new RectangleF(Match.X + i * stripe, Match.Y, stripe, Match.Height), 0, Color.FromArgb(14, 255, 255, 255));
        float middle = Circle.X + Circle.Width / 2;
        pen.Fill(new RectangleF(middle - .75f, Match.Y, 1.5f, Circle.Y - Match.Y), 0, Chalk);
        pen.Fill(new RectangleF(middle - .75f, Circle.Bottom, 1.5f, Match.Bottom - Circle.Bottom), 0, Chalk);
        pen.Outline(Circle, Circle.Width / 2, Chalk, false);
    }

    // The home side is on top, as in every fixture list.
    static void DrawSide(NotchPen pen, UnitedMatch match, bool home, float top)
    {
        bool united = match.Home == home;
        string name = united ? "Man United" : match.Opponent;
        pen.Write(name, pen.Large, NotchPen.White, 40, top, match.Playing ? 128 : 160, 28);
        if (!match.Playing) return;
        string goals = (united ? match.Ours : match.Theirs).ToString();
        pen.Write(goals, pen.Large, NotchPen.White, new RectangleF(166, top, 32, 28), NotchPen.Right);
    }

    // In the centre circle: how long until kick-off, or the minute being played.
    static void DrawCentre(NotchPen pen, UnitedMatch match)
    {
        string count = "", unit = "";
        if (match.Playing) count = match.Clock;
        else Countdown(match.Start, out count, out unit);
        bool large = count.Length <= 2;
        float middle = Circle.Y + Circle.Height / 2;
        var place = new RectangleF(Circle.X, unit.Length > 0 ? Circle.Y + 6 : middle - 20, Circle.Width, unit.Length > 0 ? 58 : 40);
        pen.Write(count, large ? pen.Huge : pen.Large, NotchPen.White, place, NotchPen.Middle);
        pen.Write(unit, pen.Small, Cream, new RectangleF(Circle.X, middle + 17, Circle.Width, 18), NotchPen.Middle);
    }

    void DrawForm(NotchPen pen)
    {
        pen.Write(matches.Standing, pen.Strong, NotchPen.White, 330, 58, 208, 22);
        var last = matches.Last(5);
        for (int i = 0; i < last.Count; i++)
        {
            string result = last[i].Result;
            var mark = new RectangleF(330 + i * 31, 84, 25, 25);
            pen.Fill(mark, 12.5f, result == "W" ? Won : result == "L" ? NotchPen.Red : Drawn);
            pen.Write(result, pen.Small, NotchPen.Dark, mark, NotchPen.Middle);
        }
    }

    void DrawComing(NotchPen pen)
    {
        var after = matches.Coming.Skip(matches.Live == null ? 1 : 0).Take(3).ToList();
        for (int i = 0; i < after.Count; i++)
        {
            float top = 120 + i * 21;
            string where = after[i].Home ? " (home)" : " (away)";
            pen.Write(after[i].Start.ToString("d MMM", English), pen.Small, pen.Accent, 330, top, 50, 20);
            pen.Write(after[i].Opponent + where, pen.Small, NotchPen.White, 380, top, 158, 20);
        }
    }

    static void Countdown(DateTime start, out string count, out string unit)
    {
        var left = start - DateTime.Now;
        int days = (start.Date - DateTime.Today).Days;
        unit = "";
        if (left <= TimeSpan.Zero) count = "Soon";
        else if (left.TotalMinutes < 100) Count(Math.Ceiling(left.TotalMinutes), "minute", out count, out unit);
        else if (left.TotalHours < 24) Count(Math.Round(left.TotalHours), "hour", out count, out unit);
        else Count(days, "day", out count, out unit);
    }

    static void Count(double number, string name, out string count, out string unit)
    {
        count = number.ToString(English);
        unit = number == 1 ? name : name + "s";
    }
}
