// Decides when the battery is news: at 20, 10 and 5 percent, and once it is full.
using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class BatteryReading
{
    public int Percent;
    public bool Plugged;
    public int Minutes; // left, or 0 when Windows doesn't know yet

    // Nothing on a computer without a battery.
    public static BatteryReading Now()
    {
        var power = SystemInformation.PowerStatus;
        bool unknown = (int)power.BatteryChargeStatus == 255 || power.BatteryLifePercent > 1;
        if (unknown || (power.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) != 0) return null;
        return new BatteryReading
        {
            Percent = (int)Math.Round(power.BatteryLifePercent * 100),
            Plugged = power.PowerLineStatus == PowerLineStatus.Online,
            Minutes = Math.Max(0, power.BatteryLifeRemaining / 60),
        };
    }
}

class BatteryWatch
{
    const int Nothing = 101, Recovered = 3, NoLongerFull = 95;
    static readonly int[] Steps = { 5, 10, 20 };
    static readonly string[] Endings = { null, "It sleeps", "It hibernates", "It shuts down" };

    readonly Func<string> ending;
    int said = Nothing; // the lowest step told since it was last charged
    bool? full;

    public BatteryWatch(Func<string> ending) { this.ending = ending; }

    public DeskAlert Look(BatteryReading now)
    {
        if (now == null) return null;
        if (now.Plugged && now.Percent > said + Recovered) said = Nothing; // a loose plug doesn't start it over
        return now.Plugged ? Full(now) : Low(now);
    }

    DeskAlert Low(BatteryReading now)
    {
        if (now.Percent < NoLongerFull) full = false;
        int step = Steps.FirstOrDefault(one => now.Percent <= one);
        if (step == 0 || step >= said) return null;
        said = step;
        string left = now.Minutes > 0 ? "About " + Length(now.Minutes) + " left" : "Plug it in soon";
        string end = step <= 10 ? ending() : null;
        return new DeskAlert
        {
            Kind = "battery",
            Title = (step == 5 ? "Plug in now, battery at " : "Battery at ") + now.Percent + "%",
            Note = end == null ? left : left + ". " + end,
            Glyph = "\uEBA1",
            Opens = "ms-settings:batterysaver",
            Warning = true,
            Urgent = step <= 10,
            Over = delegate { return said != step || IsPlugged(); },
        };
    }

    // Already full when Desk starts is not news.
    DeskAlert Full(BatteryReading now)
    {
        bool before = full ?? now.Percent >= 100;
        full = before || now.Percent >= 100;
        if (before || !full.Value) return null;
        return new DeskAlert
        {
            Kind = "full",
            Title = "Battery is full",
            Note = "You can unplug the charger",
            Glyph = "\uEBAA",
            Opens = "ms-settings:batterysaver",
            Over = delegate { return !IsPlugged(); },
        };
    }

    static bool IsPlugged() { return SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Online; }

    static string Length(int minutes)
    {
        if (minutes < 60) return minutes + " min";
        return minutes / 60 + " h" + (minutes % 60 == 0 ? "" : " " + minutes % 60 + " min");
    }

    /* ---------- what Windows does when it is almost empty ---------- */

    static Guid battery = new Guid("e73a048d-bf27-4f12-9731-8b2076e8891f");
    static Guid criticalLevel = new Guid("9a66d8d7-4ff7-4ef9-b5a2-5a326ca2a469");
    static Guid criticalAction = new Guid("637ea02f-bbcb-4015-8e2c-a1c7b9c0b546");

    // Such as "It hibernates at 3%", or nothing when Windows is set to do nothing.
    public static string Ending()
    {
        IntPtr plan;
        if (PowerGetActiveScheme(IntPtr.Zero, out plan) != 0) return null;
        try
        {
            uint level, action;
            if (PowerReadDCValueIndex(IntPtr.Zero, plan, ref battery, ref criticalLevel, out level) != 0) return null;
            if (PowerReadDCValueIndex(IntPtr.Zero, plan, ref battery, ref criticalAction, out action) != 0) return null;
            return action == 0 || action >= Endings.Length ? null : Endings[action] + " at " + level + "%";
        }
        finally { LocalFree(plan); }
    }

    [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr plan);
    [DllImport("powrprof.dll")] static extern uint PowerReadDCValueIndex(IntPtr root, IntPtr plan, ref Guid group, ref Guid setting, out uint value);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr memory);
}
