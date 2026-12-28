// What is coming up, beside a timer.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;

class DayPage : NotchPage
{
    static readonly CultureInfo English = CultureInfo.InvariantCulture;
    static readonly RectangleF PlanArea = new RectangleF(140, 54, 226, 140), Stop = new RectangleF(430, 162, 64, 28);
    static readonly RectangleF Dial = new RectangleF(414, 58, 96, 96), Ribbon = new RectangleF(24, 214, 512, 14);
    static readonly int[] Lengths = { 5, 15, 25, 45 };

    readonly NotchNews news;
    readonly NotchActions act;
    double longest; // the timer's full length, for its ring
    DateTime endsAt;

    public DayPage(NotchNews news, NotchActions act)
    {
        this.news = news;
        this.act = act;
    }

    public override string Title { get { return "Today"; } }
    public override string Glyph { get { return "\uE787"; } }
    public override float Height { get { return 262; } }
    public override Color Accent { get { return Color.FromArgb(246, 190, 126); } }

    public override string Moving()
    {
        return news.TimerRunning ? Math.Ceiling((news.TimerEnd - DateTime.Now).TotalSeconds).ToString() : "";
    }

    static RectangleF ChipArea(int index) { return new RectangleF(388 + index % 2 * 76, 90 + index / 2 * 48, 70, 40); }

    public override void AddButtons(List<NotchButton> all)
    {
        Add(all, PlanArea, act.OpenCalendar);
        if (news.TimerRunning)
        {
            Add(all, Stop, delegate { act.TellPage("timer", 0); });
            return;
        }
        for (int i = 0; i < Lengths.Length; i++)
        {
            int minutes = Lengths[i];
            Add(all, ChipArea(i), delegate { act.TellPage("timer", minutes); });
        }
    }

    public override void Draw(NotchPen pen)
    {
        if (pen.IsOver(PlanArea)) pen.Fill(PlanArea, 14, NotchPen.Faint);
        DrawPlan(pen);
        DrawDate(pen);
        DayRibbon.Draw(pen, Ribbon, news.Plan);
        if (news.TimerRunning) DrawTimer(pen);
        else
        {
            pen.Write("Start a timer", pen.Text, NotchPen.Quiet, new RectangleF(388, 58, 146, 26), NotchPen.Middle);
            for (int i = 0; i < Lengths.Length; i++) pen.Chip(ChipArea(i), Lengths[i] + " min", false);
        }
    }

    static void DrawDate(NotchPen pen)
    {
        var today = DateTime.Now;
        pen.Write(today.ToString("dddd", English), pen.Strong, pen.Accent, 24, 58, 112, 22);
        pen.Write(today.Day.ToString(), pen.Huge, NotchPen.White, 17, 76, 120, 72);
        pen.Write(today.ToString("MMMM", English), pen.Text, NotchPen.White, 24, 150, 112, 20);
    }

    void DrawTimer(NotchPen pen)
    {
        double left = (news.TimerEnd - DateTime.Now).TotalSeconds;
        if (news.TimerEnd != endsAt)
        {
            endsAt = news.TimerEnd;
            longest = LikelyLength(left);
        }
        pen.Ring(Dial, (float)(left / longest), 5);
        pen.Write(Length(TimeSpan.FromSeconds(left)), pen.Large, NotchPen.White, Dial, NotchPen.Middle);
        pen.Chip(Stop, "Stop", false);
    }

    // The page says only when the timer ends, so after a restart its length is the shortest one that fits.
    static double LikelyLength(double left)
    {
        foreach (int minutes in Lengths) if (left <= minutes * 60 + 1) return minutes * 60;
        return left;
    }

    void DrawPlan(NotchPen pen)
    {
        var plan = news.Plan.FindAll(one => one.Until > DateTime.Now);
        if (plan.Count == 0)
        {
            pen.Write("Nothing planned", pen.Strong, NotchPen.White, new RectangleF(154, 98, 206, 22), NotchPen.Left);
            var second = new RectangleF(154, 120, 206, 20);
            pen.Write("Events and classes show here", pen.Small, NotchPen.Quiet, second, NotchPen.Left);
            return;
        }
        for (int i = 0; i < Math.Min(3, plan.Count); i++)
        {
            float top = 60 + i * 44;
            string soon = SoonOf(plan[i]);
            float room = soon.Length > 0 ? 62 : 0;
            var mark = i == 0 ? pen.Accent : Color.FromArgb(90, 255, 255, 255);
            pen.Fill(new RectangleF(150, top + 4, 3, 32), 1.5f, mark);
            pen.Write(plan[i].Title, pen.Strong, NotchPen.White, 162, top, 198 - room, 22);
            pen.Write(soon, pen.Small, pen.Accent, new RectangleF(296, top, 64, 22), NotchPen.Right);
            pen.Write(DayOf(plan[i]) + plan[i].Note, pen.Small, NotchPen.Quiet, 162, top + 20, 198, 18);
        }
    }

    static string SoonOf(NotchPlan one)
    {
        if (one.AllDay) return "";
        double minutes = Math.Ceiling((one.Start - DateTime.Now).TotalMinutes);
        return minutes <= 0 ? "Now" : minutes <= 90 ? "in " + minutes + " min" : "";
    }

    static string DayOf(NotchPlan one)
    {
        int days = (one.Start.Date - DateTime.Today).Days;
        if (days <= 0) return "";
        return (days == 1 ? "Tomorrow" : one.Start.ToString("ddd d MMM", English)) + (one.Note.Length > 0 ? ", " : "");
    }
}
