// Turns Alt+Tab and Windows+Tab into what Desk's own switcher should do. WindowsKey asks it about each key, on the
// thread of the keyboard hook, so it only decides and never waits.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

enum SwitchAsk { Next, Back, Above, Below, Choose, Cancel, CloseWindow, Overview }

class SwitchKeys
{
    const int Tab = 0x09, Shift = 0x10, Ctrl = 0x11, Alt = 0x12, Escape = 0x1B, LeftWindows = 0x5B, RightWindows = 0x5C;
    const int LeftAlt = 0xA4, RightAlt = 0xA5;
    const int Patience = 700; // milliseconds. When Desk is stuck for longer, Windows' own switcher takes over

    static readonly Dictionary<int, SwitchAsk> WhileHolding = new Dictionary<int, SwitchAsk>
    {
        { Escape, SwitchAsk.Cancel },
        { 0x25, SwitchAsk.Back }, { 0x27, SwitchAsk.Next }, { 0x26, SwitchAsk.Above }, { 0x28, SwitchAsk.Below },
        { 0x2E, SwitchAsk.CloseWindow },
    };

    readonly Action<SwitchAsk> ask;
    readonly HashSet<int> swallowed = new HashSet<int>();
    bool holding; // Alt is down and the switcher is open
    int waitingSince; // when the oldest unanswered key was passed on, or 0

    public volatile bool On;

    public SwitchKeys(Action<SwitchAsk> ask) { this.ask = ask; }

    // The switcher has dealt with what was asked.
    public void Answered() { Interlocked.Exchange(ref waitingSince, 0); }

    // Gives true for a key that Windows and the other programs should not see.
    public bool Handle(int key, bool released)
    {
        if (released)
        {
            if (holding && (key == LeftAlt || key == RightAlt || key == Alt))
            {
                holding = false;
                Pass(SwitchAsk.Choose);
                return false;
            }
            return swallowed.Remove(key);
        }
        SwitchAsk wanted;
        if (key == Tab) return PressTab();
        if (!holding || !WhileHolding.TryGetValue(key, out wanted)) return false;
        if (wanted == SwitchAsk.Cancel) holding = false;
        swallowed.Add(key);
        Pass(wanted);
        return true;
    }

    bool PressTab()
    {
        bool windows = IsDown(LeftWindows) || IsDown(RightWindows), alt = IsDown(Alt);
        if (!On || windows == alt || IsDown(Ctrl) || windows && IsDown(Shift)) return false;
        if (!holding && (IsStuck() || InGame())) return false;
        bool repeated = !swallowed.Add(Tab);
        if (windows)
        {
            if (repeated) return true;
            WindowsKey.PressUnused(); // or letting go of the Windows key would open Start
            Pass(SwitchAsk.Overview);
            return true;
        }
        if (!holding) WindowsKey.PressUnused(); // or letting go of Alt would open the menu of the program in front
        holding = true;
        Pass(IsDown(Shift) ? SwitchAsk.Back : SwitchAsk.Next);
        return true;
    }

    void Pass(SwitchAsk wanted)
    {
        Interlocked.CompareExchange(ref waitingSince, Environment.TickCount | 1, 0);
        ask(wanted);
    }

    bool IsStuck()
    {
        int since = Thread.VolatileRead(ref waitingSince);
        return since != 0 && Environment.TickCount - since > Patience;
    }

    // A game that has the whole screen to itself can't have another window over it.
    static bool InGame()
    {
        int state;
        return SHQueryUserNotificationState(out state) == 0 && state == 3;
    }

    public static bool AltIsDown { get { return IsDown(Alt); } }
    static bool IsDown(int key) { return GetAsyncKeyState(key) < 0; }

    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
}
