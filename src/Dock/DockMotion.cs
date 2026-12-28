// The dock's movement. The icon under the pointer grows and lifts on a spring, its neighbours a little.
// The bar and everything else on it stay still: a dock that shifts about is unpleasant to look at.
using System;
using System.Collections.Generic;
using System.Drawing;

// What the pointer is doing on the dock.
class DockPointer
{
    public DockSlot Over, Pressed, Dragged;
    public bool Previewing; // pictures of the open windows stand where the name would
    public int X; // inside the bar
}

// How one slot looks right now.
class SlotMotion
{
    public readonly Spring X; // its middle, measured from the middle of the bar
    public readonly Spring Size; // 0 when it has just arrived
    public readonly Spring Swell = new Spring(0, 24, .28f); // 1 right under the pointer, less for its neighbours
    public readonly Spring Hover = new Spring(0, 22, 0);
    public readonly Spring Press = new Spring(0, 34, .45f);
    public readonly Spring Mark = new Spring(0, 20, .2f);
    public float Jump;
    public float JumpTime = -1; // seconds since it was opened, or below 0
    public bool Held;

    public SlotMotion(float x, float size)
    {
        X = new Spring(x, 18, 0);
        Size = new Spring(size, 18, .3f);
    }

    public Spring[] All { get { return new[] { X, Size, Swell, Hover, Press, Mark }; } }
}

class DockMotion
{
    public const float MostSwell = .22f; // how much larger the icon under the pointer gets, within the gap beside it
    const float Reach = 1.6f; // how many icons away the swelling ends
    const float JumpLength = .4f, Jumps = 2; // seconds for one jump, and how many

    readonly Dictionary<string, SlotMotion> slots = new Dictionary<string, SlotMotion>();
    readonly Spring barWidth = new Spring(0, 18, 0), tip = new Spring(0, 26, .3f);
    public string TipText = "", TipSlot = "";
    public bool Calm; // animations are off in Windows: nothing swells
    float pointer;

    public float BarWidth { get { return barWidth.Value; } }
    public float TipShown { get { return tip.Value; } }

    public SlotMotion Of(DockSlot slot) { return slots[slot.Key]; }

    public void Aim(DockLayout layout, DockPointer at, IntPtr active)
    {
        bool first = slots.Count == 0;
        var gone = new HashSet<string>(slots.Keys);
        bool swells = !Calm && at.Dragged == null && at.Over != null && at.Over.App != null;
        if (swells) pointer = at.X - layout.Bar.Width / 2f;
        foreach (var slot in layout.Slots)
        {
            gone.Remove(slot.Key);
            float x = slot.Area.X + slot.Area.Width / 2f - layout.Bar.Width / 2f;
            SlotMotion motion;
            if (!slots.TryGetValue(slot.Key, out motion)) slots[slot.Key] = motion = new SlotMotion(x, first ? 1 : 0);
            motion.Size.Aim = 1;
            motion.Held = slot == at.Dragged;
            motion.X.Aim = motion.Held ? at.X - layout.Bar.Width / 2f : x;
            if (motion.Held) motion.X.Finish(); // stays under the pointer
            motion.Swell.Aim = motion.Held ? .4f : swells && slot.App != null ? Nearness(x, layout) : 0;
            motion.Hover.Aim = slot == at.Over || motion.Held ? 1 : 0;
            motion.Press.Aim = slot == at.Pressed && !motion.Held ? 1 : 0;
            bool inUse = slot.App != null && slot.App.Windows.Exists(window => window.Handle == active);
            motion.Mark.Aim = inUse ? 1 : 0;
        }
        foreach (string key in gone) slots.Remove(key);
        barWidth.Aim = layout.Bar.Width;
        bool named = at.Over != null && at.Dragged == null && !at.Previewing && at.Over.Label.Length > 0;
        tip.Aim = named ? 1 : 0;
        if (named)
        {
            TipText = at.Over.Label;
            TipSlot = at.Over.Key;
        }
        if (first) Finish();
    }

    // 1 under the pointer, easing down to 0 a couple of icons away.
    float Nearness(float x, DockLayout layout)
    {
        float away = Math.Abs(x - pointer) / (layout.Icon + layout.Px(DockLayout.Gap)) / Reach;
        if (away >= 1) return 0;
        float wave = (float)Math.Cos(away * Math.PI / 2);
        return wave * wave;
    }

    // The icon hops while its app is starting.
    public void Jump(DockSlot slot)
    {
        SlotMotion motion;
        if (slots.TryGetValue(slot.Key, out motion)) motion.JumpTime = 0;
    }

    // Moves everything on by a moment. Gives false when all of it has arrived.
    public bool Step(float seconds)
    {
        bool moving = barWidth.Move(seconds, .3f);
        moving |= tip.Move(seconds, .01f);
        foreach (var slot in slots.Values)
        {
            moving |= slot.X.Move(seconds, .3f);
            foreach (var part in new[] { slot.Size, slot.Swell, slot.Hover, slot.Press, slot.Mark })
                moving |= part.Move(seconds, .006f);
            moving |= StepJump(slot, seconds);
        }
        return moving;
    }

    static bool StepJump(SlotMotion slot, float seconds)
    {
        if (slot.JumpTime < 0) return false;
        slot.JumpTime += seconds;
        float turn = slot.JumpTime / JumpLength;
        if (turn >= Jumps)
        {
            slot.JumpTime = -1;
            slot.Jump = 0;
            return true; // one more picture, with the icon back down
        }
        float height = turn < 1 ? 1 : .45f; // the second jump is lower
        slot.Jump = height * (float)Math.Sin(Math.PI * (turn % 1));
        return true;
    }

    public void Finish()
    {
        barWidth.Finish();
        tip.Finish();
        foreach (var slot in slots.Values)
        {
            foreach (var part in slot.All) part.Finish();
            slot.Jump = 0;
            slot.JumpTime = -1;
        }
    }
}
