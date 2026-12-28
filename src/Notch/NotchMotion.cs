// The notch's movement: its size swings into place, and what it holds fades from one thing to the next.
using System;
using System.Drawing;

// What the notch is showing.
enum NotchFace
{
    Pill, // the time, with a small cover or timer
    Track, // a song that has just started
    Notice, // a reminder that has just arrived
    Waiting, // a reminder nobody has looked at yet
    Open,
}

class NotchMotion
{
    static readonly SizeF[] Sizes =
    {
        new SizeF(116, 32), new SizeF(330, 44), new SizeF(420, 84), new SizeF(300, 34), new SizeF(620, 214),
    };
    const float FadeIn = .085f, FadeOut = .035f; // seconds: the old goes before the new is there

    readonly Spring width = new Spring(116, 17, .3f), height = new Spring(32, 17, .26f), drop = new Spring(0, 15, .22f);
    readonly float[] shown = { 1, 0, 0, 0, 0 };
    NotchFace face;

    public NotchFace Face { get { return face; } }
    public float Width { get { return width.Value; } }
    public float Height { get { return height.Value; } }
    public float Drop { get { return drop.Value; } } // 0 above the screen, 1 in place
    public bool Gone { get { return drop.Value == 0 && drop.Aim == 0; } }
    public float Shown(NotchFace which) { return shown[(int)which]; }
    public static SizeF SizeOf(NotchFace which) { return Sizes[(int)which]; }

    // extra: room beside the time for a cover or a timer. hover: it leans towards the pointer.
    public void Aim(NotchFace wanted, float extra, bool hover, bool visible)
    {
        face = wanted;
        var size = SizeOf(wanted);
        bool leans = hover && wanted != NotchFace.Open;
        width.Aim = size.Width + (wanted == NotchFace.Pill ? extra : 0) + (leans ? 14 : 0);
        height.Aim = size.Height + (leans ? 4 : 0);
        drop.Aim = visible ? 1 : 0;
    }

    public bool Step(float seconds)
    {
        bool moving = width.Move(seconds, .3f);
        moving |= height.Move(seconds, .3f);
        moving |= drop.Move(seconds, .004f);
        for (int i = 0; i < shown.Length; i++)
        {
            float aim = i == (int)face ? 1 : 0;
            if (shown[i] == aim) continue;
            shown[i] += (aim - shown[i]) * (1 - (float)Math.Exp(-seconds / (aim > 0 ? FadeIn : FadeOut)));
            if (Math.Abs(aim - shown[i]) < .01f) shown[i] = aim;
            moving = true;
        }
        return moving;
    }

    public void Finish()
    {
        width.Finish();
        height.Finish();
        drop.Finish();
        for (int i = 0; i < shown.Length; i++) shown[i] = i == (int)face ? 1 : 0;
    }
}
