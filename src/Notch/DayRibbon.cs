// Today as a strip of sky, from midnight to midnight, with what is planned lying on it.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

static class DayRibbon
{
    const float High = 14;

    // How the sky looks around each hour. It is a picture of the day, not the real sunrise.
    static readonly float[] Hours = { 0, 5, 6.5f, 9, 13, 16.5f, 18.5f, 20.5f, 24 };
    static readonly Color[] Sky =
    {
        Color.FromArgb(22, 27, 62), Color.FromArgb(56, 52, 108), Color.FromArgb(232, 146, 112),
        Color.FromArgb(150, 200, 226), Color.FromArgb(196, 226, 238), Color.FromArgb(244, 200, 128),
        Color.FromArgb(222, 104, 120), Color.FromArgb(62, 46, 106), Color.FromArgb(22, 27, 62),
    };

    public static void Draw(NotchPen pen, RectangleF area, List<NotchPlan> plan)
    {
        var strip = new RectangleF(area.X, area.Y, area.Width, High);
        pen.Gradient(strip, High / 2, Sky, Array.ConvertAll(Hours, hour => hour / 24));
        float now = (float)DateTime.Now.TimeOfDay.TotalDays;
        pen.Fill(new RectangleF(strip.X, strip.Y, strip.Width * now, High), High / 2, Color.FromArgb(84, 8, 10, 16));
        foreach (var one in plan)
        {
            if (one.AllDay || one.Start.Date > DateTime.Today || one.Until <= DateTime.Today) continue;
            float from = Math.Max(0, ShareOf(one.Start)), to = Math.Min(1, ShareOf(one.Until));
            var block = new RectangleF(strip.X + strip.Width * from, strip.Y + 3, strip.Width * (to - from), High - 6);
            block.Width = Math.Max(8, block.Width);
            pen.Fill(block, 4, NotchPen.White);
            pen.Outline(block, 4, NotchPen.Dark, false);
        }
        float mark = strip.X + strip.Width * now;
        pen.Fill(new RectangleF(mark - 2.5f, strip.Y - 5, 5, High + 10), 2.5f, NotchPen.Dark);
        pen.Fill(new RectangleF(mark - 1.5f, strip.Y - 4, 3, High + 8), 1.5f, NotchPen.White);
        DrawHours(pen, strip);
    }

    static float ShareOf(DateTime when) { return (float)(when - DateTime.Today).TotalDays; }

    static void DrawHours(NotchPen pen, RectangleF strip)
    {
        string[] names = { "6 am", "Noon", "6 pm" };
        for (int i = 0; i < names.Length; i++)
        {
            float middle = strip.X + strip.Width * (i + 1) / 4;
            var place = new RectangleF(middle - 30, strip.Bottom + 5, 60, 16);
            pen.Write(names[i], pen.Tiny, NotchPen.Quiet, place, NotchPen.Middle);
        }
    }
}
