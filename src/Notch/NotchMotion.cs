// The notch's movement: its size swings into place, and what it holds fades from one thing to the next.
using System;
using System.Drawing;

// What the notch is showing.
enum NotchFace
{
    Pill, // the time, with a small cover or timer
    Track, // a song that has just started
    Notice, // a reminder that has just arrived
    Open,
}

// Several things of which one is shown. The old one goes before the new one is there.
class Fade
{
    const float In = .085f, Out = .035f; // seconds

    readonly float[] shown, leaving;
    public int Aim;

    public Fade(int count)
    {
        shown = new float[count];
        shown[0] = 1;
        leaving = new float[count];
        for (int i = 0; i < count; i++) leaving[i] = Out;
    }

    // Lets one of them take longer to go.
    public void Linger(int which, float seconds) { leaving[which] = seconds; }

    public float this[int which] { get { return shown[which]; } }

    public bool Move(float seconds)
    {
        bool moving = false;
        for (int i = 0; i < shown.Length; i++)
        {
            float aim = i == Aim ? 1 : 0;
            if (shown[i] == aim) continue;
            shown[i] += (aim - shown[i]) * (1 - (float)Math.Exp(-seconds / (aim > 0 ? In : leaving[i])));
            if (Math.Abs(aim - shown[i]) < .01f) shown[i] = aim;
            moving = true;
        }
        return moving;
    }

    public void Finish()
    {
        for (int i = 0; i < shown.Length; i++) shown[i] = i == Aim ? 1 : 0;
    }
}

class NotchMotion
{
    // The open notch is as high as its tab needs.
    static readonly SizeF[] Sizes =
    {
        new SizeF(116, 32), new SizeF(330, 44), new SizeF(420, 84), new SizeF(NotchPage.Width, 0),
    };

    const float NoticeLeaves = .08f; // seconds
    const float Unhurried = .55f; // how fast a message slides away, against everything else

    readonly Spring width = new Spring(116, 17, .3f), height = new Spring(32, 17, .26f), drop = new Spring(0, 15, .22f);
    readonly Spring tab = new Spring(0, 24, .2f);
    readonly Fade faces = new Fade(4), pages = new Fade(NotchPages.Count);
    NotchFace face;

    public NotchMotion() { faces.Linger((int)NotchFace.Notice, NoticeLeaves); }

    public NotchFace Face { get { return face; } }
    public float Width { get { return width.Value; } }
    public float Height { get { return height.Value; } }
    public float Drop { get { return drop.Value; } } // 0 above the screen, 1 in place
    public bool Gone { get { return drop.Value == 0 && drop.Aim == 0; } }
    public float Tab { get { return tab.Value; } } // where the chosen tab's mark is, counted in tabs
    public float Shown(NotchFace which) { return faces[(int)which]; }
    public float PageShown(int page) { return pages[page]; }
    public static float WidthOf(NotchFace which) { return Sizes[(int)which].Width; }

    public void AimPage(int page)
    {
        pages.Aim = page;
        tab.Aim = page;
    }

    // Opening starts on the right tab, without sliding there.
    public void JumpToPage(int page)
    {
        AimPage(page);
        pages.Finish();
        tab.Finish();
    }

    // It slides up in one piece above a window, instead of shrinking on its way out.
    bool MessageLeaves { get { return drop.Aim == 0 && face == NotchFace.Pill && faces.Aim == (int)NotchFace.Notice; } }

    // extra: room beside the time for a cover or a timer. hover: it leans towards the pointer.
    public void Aim(NotchFace wanted, float extra, float openHeight, bool hover, bool visible)
    {
        bool gone = Gone;
        face = wanted;
        drop.Aim = visible ? 1 : 0;
        if (MessageLeaves && !gone) return;
        faces.Aim = (int)wanted;
        var size = Sizes[(int)wanted];
        bool open = wanted == NotchFace.Open, leans = hover && !open;
        width.Aim = size.Width + (wanted == NotchFace.Pill ? extra : 0) + (leans ? 14 : 0);
        height.Aim = open ? openHeight : size.Height + (leans ? 4 : 0);
        if (!gone || wanted == NotchFace.Notice) return;
        // Out of sight it can change at once, so it comes back in its new shape.
        width.Finish();
        height.Finish();
        faces.Finish();
    }

    public bool Step(float seconds)
    {
        bool moving = width.Move(seconds, .3f);
        moving |= height.Move(seconds, .3f);
        moving |= drop.Move(MessageLeaves ? seconds * Unhurried : seconds, .004f);
        moving |= tab.Move(seconds, .01f);
        moving |= faces.Move(seconds);
        moving |= pages.Move(seconds);
        return moving;
    }

    public void Finish()
    {
        width.Finish();
        height.Finish();
        drop.Finish();
        tab.Finish();
        faces.Finish();
        pages.Finish();
    }
}
