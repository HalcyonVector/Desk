// Where everything on the dock goes. Sizes are for a screen at 100% and grow with Windows' display scale.
using System;
using System.Collections.Generic;
using System.Drawing;

enum DockPart { Start, App, Divider, Add, Settings, HiddenIcons, Status, Clock, Desktop }

class DockSlot
{
    public DockPart Part;
    public DockApp App;
    public string Key; // the same for the same thing in the next layout, so it can move there
    public Rectangle Area;
    public string Label = "";
}

class DockLayout
{
    public const float BarHeight = 60, BottomGap = 10, TipRoom = 46;
    // Windows keeps 48 free under Start, so the slim dock fits there with a little air around it.
    public const float SlimRoom = 48;
    const float SlimBar = 42, SlimGap = 2, SlimIcon = 31;
    const float LargestIcon = 44, SmallestIcon = 26, Gap = 7, Edge = 9;

    public readonly List<DockSlot> Slots = new List<DockSlot>();
    public readonly float Scale;
    public Rectangle Bar; // from the left end of the bar and the top of the dock's window
    public int Height;
    public int Icon;
    int x;

    public DockLayout(DockApps apps, float scale, int screenWidth, int clockWidth)
    {
        Scale = scale;
        Icon = Px(FittingIcon(apps.All.Count, scale, screenWidth, clockWidth));
        x = Px(Edge);
        Add(DockPart.Start, Px(40), "Start");
        AddApps(apps);
        Add(DockPart.Divider, Px(9), "");
        Add(DockPart.Add, Px(34), "Add apps");
        Add(DockPart.Settings, Px(34), "Desk settings");
        Add(DockPart.HiddenIcons, Px(28), "Windows taskbar icons");
        Add(DockPart.Status, Px(82), "Wi-Fi, volume and battery");
        Add(DockPart.Clock, clockWidth, "");
        Add(DockPart.Desktop, Px(20), "Show desktop");
        int width = x - Px(Gap) + Px(Edge) - Px(3);
        width += width % 2; // so its middle is on a whole pixel
        Bar = new Rectangle(0, Px(TipRoom), width, Px(BarHeight));
        Height = Px(TipRoom + BarHeight + BottomGap);
    }

    void AddApps(DockApps apps)
    {
        bool split = false;
        foreach (var app in apps.All)
        {
            if (!app.Kept && !split && apps.KeptCount > 0)
            {
                Add(DockPart.Divider, Px(9), "");
                Slots[Slots.Count - 1].Key = "open apps";
            }
            split |= !app.Kept;
            Add(DockPart.App, Icon, app.Name);
            Slots[Slots.Count - 1].App = app;
            Slots[Slots.Count - 1].Key = "app " + app.Key;
        }
    }

    // Icons shrink a little when many apps are open, so the dock never runs off the screen.
    static float FittingIcon(int count, float scale, int screenWidth, int clockWidth)
    {
        float others = 40 + 9 + 9 + 34 + 34 + 28 + 82 + 20 + Gap * 9 + Edge * 2 + 24;
        float room = (screenWidth - clockWidth) / scale - others;
        return Math.Max(SmallestIcon, Math.Min(LargestIcon, room / Math.Max(1, count) - Gap));
    }

    // slim: 0 for the usual dock, 1 for the one under Start, and anything between while it changes.
    public RectangleF BarWhen(float slim)
    {
        float bottom = Bar.Bottom + (Height - SlimGap * Scale - Bar.Bottom) * slim;
        float tall = Bar.Height + (SlimBar * Scale - Bar.Height) * slim;
        return new RectangleF(Bar.X, bottom - tall, Bar.Width, tall);
    }

    public float IconWhen(float slim) { return Icon + (Math.Min(Icon, SlimIcon * Scale) - Icon) * slim; }

    public int Px(float size) { return (int)Math.Round(size * Scale); }

    void Add(DockPart part, int width, string label)
    {
        var area = new Rectangle(x, Px(TipRoom), width, Px(BarHeight));
        Slots.Add(new DockSlot { Part = part, Key = part.ToString(), Label = label, Area = area });
        x += width + Px(Gap);
    }

    public DockSlot At(Point point)
    {
        foreach (var slot in Slots)
        {
            var area = Rectangle.Inflate(slot.Area, Px(Gap) / 2, 0); // no dead gaps between icons
            if (slot.Part != DockPart.Divider && area.Contains(point)) return slot;
        }
        return null;
    }
}
