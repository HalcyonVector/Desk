// Closes Start when the pointer rests on an app on the dock, so the Windows key can be used just to get to the dock.
using System;
using System.Drawing;
using System.Windows.Forms;

class StartGivesWay : IDisposable
{
    const int Rest = 160; // milliseconds, so passing over an app on the way to Start keeps it open

    readonly Timer timer = new Timer { Interval = Rest };
    readonly Func<bool> startOpen;
    Point from; // where the pointer was when Start opened. The dock can come up underneath it
    bool wasOpen;

    public StartGivesWay(Func<bool> startOpen, Action close)
    {
        this.startOpen = startOpen;
        timer.Tick += delegate
        {
            timer.Stop();
            if (startOpen()) close();
        };
    }

    public void Dispose() { timer.Dispose(); }

    // Called whenever Start, or any other panel, opens or closes.
    public void PanelChanged()
    {
        bool open = startOpen();
        if (open && !wasOpen) from = Cursor.Position;
        if (!open) timer.Stop();
        wasOpen = open;
    }

    public void PointAt(DockSlot slot)
    {
        bool onApp = slot != null && slot.Part == DockPart.App;
        if (!onApp) timer.Stop();
        else if (startOpen() && Cursor.Position != from && !timer.Enabled) timer.Start();
    }
}
