// A value that swings to where it is sent: it goes a little too far, then settles. A new aim halfway
// keeps the speed it had, so nothing ever jerks.
using System;

class Spring
{
    const float Step = 1 / 240f; // small steps give the same movement at any refresh rate

    readonly float pull, drag;
    public float Value, Aim, Speed;

    // pace: how quickly it gets there. bounce: 0 stops dead, .3 swings past by about 5%.
    public Spring(float start, float pace, float bounce)
    {
        Value = Aim = start;
        pull = pace * pace;
        drag = 2 * pace * (1 - bounce);
    }

    // Gives false once it has arrived.
    public bool Move(float seconds, float close)
    {
        if (Value == Aim) return false;
        for (float left = seconds; left > 0; left -= Step)
        {
            float part = Math.Min(left, Step);
            Speed += ((Aim - Value) * pull - Speed * drag) * part;
            Value += Speed * part;
        }
        if (Math.Abs(Aim - Value) < close && Math.Abs(Speed) < close * 20) Finish();
        return true;
    }

    public void Finish()
    {
        Value = Aim;
        Speed = 0;
    }
}
