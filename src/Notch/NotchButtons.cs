// Where everything that can be clicked is in the notch, in units at 100%, from its top left corner.
using System.Collections.Generic;
using System.Drawing;

enum NotchPart { None, Previous, Toggle, Next, Line, Timer, StopTimer, Plan, Dismiss }

class NotchButton
{
    public NotchPart Part;
    public RectangleF Area;
    public int Minutes; // for a timer
}

static class NotchButtons
{
    public static readonly RectangleF Cover = new RectangleF(24, 54, 92, 92);
    public static readonly RectangleF Line = new RectangleF(132, 102, 176, 4);
    public static readonly RectangleF PlanArea = new RectangleF(336, 50, 264, 150);
    static readonly int[] Lengths = { 5, 15, 25, 45 };

    public static readonly NotchButton Dismiss = new NotchButton
    {
        Part = NotchPart.Dismiss,
        Area = new RectangleF(380, 26, 30, 32), // on a reminder
    };

    public static List<NotchButton> For(NotchNews news)
    {
        var all = new List<NotchButton>();
        var track = news.Track;
        if (track != null)
        {
            if (track.HasPrevious) Add(all, NotchPart.Previous, new RectangleF(154, 118, 40, 34));
            Add(all, NotchPart.Toggle, new RectangleF(200, 118, 40, 34));
            if (track.HasNext) Add(all, NotchPart.Next, new RectangleF(246, 118, 40, 34));
            if (track.CanSeek && track.Length > 0) Add(all, NotchPart.Line, RectangleF.Inflate(Line, 4, 8));
        }
        if (news.TimerRunning) Add(all, NotchPart.StopTimer, new RectangleF(248, 164, 60, 30));
        else
            for (int i = 0; i < Lengths.Length; i++)
            {
                Add(all, NotchPart.Timer, new RectangleF(76 + i * 59, 164, 54, 30));
                all[all.Count - 1].Minutes = Lengths[i];
            }
        Add(all, NotchPart.Plan, PlanArea);
        return all;
    }

    static void Add(List<NotchButton> all, NotchPart part, RectangleF area)
    {
        all.Add(new NotchButton { Part = part, Area = area });
    }
}
