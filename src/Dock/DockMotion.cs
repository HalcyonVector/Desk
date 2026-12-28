// The dock's movement: every icon eases towards where it belongs, so a change of mind halfway never jumps.
using System;
using System.Collections.Generic;
using System.Drawing;

// What the pointer is doing on the dock.
class DockPointer
{
    public DockSlot Over, Pressed, Dragged;
    public int DragX; // the middle of the icon being dragged, inside the bar
}

// How one slot looks right now.
class SlotMotion
{
    public float X; // its middle, measured from the middle of the bar
    public float Size = 1; // 0 when it has just arrived
    public float Hover, Press, Mark, Jump;
    public float AimX, AimHover, AimPress, AimMark;
    public float JumpTime = -1; // seconds since it was opened, or below 0
    public bool Held;
}

class DockMotion
{
    const float JumpLength = .36f, Jumps = 2; // seconds for one jump, and how many

    readonly Dictionary<string, SlotMotion> slots = new Dictionary<string, SlotMotion>();
    public float BarWidth, TipShown;
    public float Slim; // 0 for the usual dock, 1 for the slim one under Start
    public string TipText = "", TipSlot = "";
    float aimWidth, aimTip, aimSlim;

    public SlotMotion Of(DockSlot slot) { return slots[slot.Key]; }

    public void Aim(DockLayout layout, DockPointer pointer, IntPtr active, bool slim)
    {
        aimSlim = slim ? 1 : 0;
        bool first = slots.Count == 0;
        var gone = new HashSet<string>(slots.Keys);
        foreach (var slot in layout.Slots)
        {
            gone.Remove(slot.Key);
            float x = slot.Area.X + slot.Area.Width / 2f - layout.Bar.Width / 2f;
            SlotMotion motion;
            if (!slots.TryGetValue(slot.Key, out motion)) slots[slot.Key] = motion = new SlotMotion { X = x, Size = first ? 1 : 0 };
            motion.Held = slot == pointer.Dragged;
            motion.AimX = motion.Held ? pointer.DragX - layout.Bar.Width / 2f : x;
            motion.AimHover = slot == pointer.Over || motion.Held ? 1 : 0;
            motion.AimPress = slot == pointer.Pressed && !motion.Held ? 1 : 0;
            bool inUse = slot.App != null && slot.App.Windows.Exists(window => window.Handle == active);
            motion.AimMark = inUse ? 1 : 0;
        }
        foreach (string key in gone) slots.Remove(key);
        aimWidth = layout.Bar.Width;
        // Under Start there is no room for a label.
        bool tip = !slim && pointer.Over != null && pointer.Dragged == null && pointer.Over.Label.Length > 0;
        aimTip = tip ? 1 : 0;
        if (tip)
        {
            TipText = pointer.Over.Label;
            TipSlot = pointer.Over.Key;
        }
        if (first) Finish();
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
        bool moving = Ease(ref BarWidth, aimWidth, seconds, .07f, .5f);
        moving |= Ease(ref Slim, aimSlim, seconds, .06f, .01f);
        moving |= Ease(ref TipShown, aimTip, seconds, .045f, .02f);
        foreach (var slot in slots.Values)
        {
            moving |= Ease(ref slot.X, slot.AimX, seconds, slot.Held ? .015f : .07f, .5f);
            moving |= Ease(ref slot.Size, 1, seconds, .07f, .01f);
            moving |= Ease(ref slot.Hover, slot.AimHover, seconds, .05f, .02f);
            moving |= Ease(ref slot.Press, slot.AimPress, seconds, .035f, .02f);
            moving |= Ease(ref slot.Mark, slot.AimMark, seconds, .06f, .02f);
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

    // Covers the same share of what is left in the same time, whatever the screen's refresh rate.
    static bool Ease(ref float value, float aim, float seconds, float pace, float close)
    {
        if (value == aim) return false;
        value += (aim - value) * (1 - (float)Math.Exp(-seconds / pace));
        if (Math.Abs(aim - value) < close) value = aim;
        return true;
    }

    public void Finish()
    {
        BarWidth = aimWidth;
        Slim = aimSlim;
        TipShown = aimTip;
        foreach (var slot in slots.Values)
        {
            slot.X = slot.AimX;
            slot.Size = 1;
            slot.Hover = slot.AimHover;
            slot.Press = slot.AimPress;
            slot.Mark = slot.AimMark;
            slot.Jump = 0;
            slot.JumpTime = -1;
        }
    }
}
