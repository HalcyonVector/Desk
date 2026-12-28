// One tab of the open notch. It says what can be clicked, draws itself, and does what is asked.
using System;
using System.Collections.Generic;
using System.Drawing;

class NotchButton
{
    public RectangleF Area;
    public Action Click;
    public Action<float> Slide; // moved along its rail, from 0 to 1
    public RectangleF Rail;
    public float Now; // where the slider stands, for the mouse wheel
    public Func<string[]> Files; // what can be dragged out of the notch from here

    // How far along the rail a place is. A rail that stands up fills from the bottom.
    public float ShareAt(PointF place)
    {
        bool standing = Rail.Height > Rail.Width;
        float share = standing ? (Rail.Bottom - place.Y) / Rail.Height : (place.X - Rail.X) / Rail.Width;
        return Math.Max(0, Math.Min(1, share));
    }
}

abstract class NotchPage
{
    public const float Width = 560, Side = 24, Top = 56; // the space the tabs leave

    public Action Changed = delegate { }; // something it shows is different

    public abstract string Title { get; }
    public abstract string Glyph { get; }
    public abstract float Height { get; }
    public abstract Color Accent { get; } // the light this tab gives
    public abstract void Draw(NotchPen pen);
    public abstract void AddButtons(List<NotchButton> all);

    public virtual void Opened() { }
    public virtual void EachSecond() { } // while it is on screen
    public virtual string Moving() { return ""; } // the parts that change by themselves

    protected static void Add(List<NotchButton> all, RectangleF area, Action click)
    {
        all.Add(new NotchButton { Area = area, Click = click });
    }

    protected static void AddSlider(List<NotchButton> all, RectangleF rail, float now, Action<float> slide)
    {
        all.Add(new NotchButton { Area = RectangleF.Inflate(rail, 6, 11), Rail = rail, Now = now, Slide = slide });
    }

    protected static bool OverSlider(NotchPen pen, RectangleF rail)
    {
        return pen.Over != null && pen.Over.Slide != null && pen.Over.Rail == rail;
    }

    public static string Length(TimeSpan span)
    {
        return span.TotalHours >= 1 ? span.ToString(@"h\:mm\:ss") : span.ToString(@"m\:ss");
    }
}
