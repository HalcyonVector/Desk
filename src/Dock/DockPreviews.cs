// When window previews come and go: after resting on an app's icon, and until the pointer leaves both of them.
using System;
using System.Drawing;
using System.Windows.Forms;

class DockPreviews : IDisposable
{
    const int Rest = 380, Look = 120; // milliseconds: before they open, and between looks at the pointer
    const int Patience = 2; // looks the pointer may be elsewhere, on its way from the icon to a picture

    readonly DockStage stage;
    readonly Action changed;
    readonly PreviewWindow window = new PreviewWindow();
    readonly Timer timer = new Timer();
    string key = ""; // the app they are for, or are about to be for
    int away;

    public DockPreviews(DockStage stage, Action<IntPtr> choose, Action changed)
    {
        this.stage = stage;
        this.changed = changed;
        window.Chosen = delegate(IntPtr chosen)
        {
            Close();
            choose(chosen);
        };
        timer.Tick += delegate { Tick(); };
    }

    public bool IsOpen { get; private set; }

    static bool HasWindows(DockSlot slot) { return slot != null && slot.App != null && slot.App.Windows.Count > 0; }
    bool Fits(DockSlot slot) { return PreviewWindow.Fits(slot.App.Windows.Count, stage.Scale, Screen.PrimaryScreen.Bounds.Width); }

    // The pointer went to another icon, or to none.
    public void Over(DockSlot slot)
    {
        if (HasWindows(slot) && Fits(slot))
        {
            if (IsOpen) Open(slot);
            else
            {
                key = slot.Key;
                timer.Interval = Rest;
                timer.Stop();
                timer.Start();
            }
        }
        else if (!IsOpen) timer.Stop();
    }

    // Gives false when there are too many windows to show side by side.
    public bool Open(DockSlot slot)
    {
        if (!Fits(slot)) return false;
        bool first = !IsOpen;
        key = slot.Key;
        away = 0;
        IsOpen = stage.Pointer.Previewing = true;
        window.ShowFor(slot.App.Windows, stage.Bar.X + slot.Area.X + slot.Area.Width / 2, stage.Bar, stage.Scale, stage.Glass);
        timer.Interval = Look;
        timer.Start();
        if (first) changed();
        return true;
    }

    void Tick()
    {
        var slot = Slot();
        if (!IsOpen)
        {
            timer.Stop();
            if (stage.Shown && HasWindows(slot) && stage.Pointer.Over == slot) Open(slot);
            return;
        }
        var at = Cursor.Position;
        bool here = window.Bounds.Contains(at) || slot != null && stage.Layout.At(stage.ToLayout(at)) == slot;
        away = here ? 0 : away + 1;
        if (away > Patience) Close();
    }

    DockSlot Slot() { return stage.Layout.Slots.Find(slot => slot.Key == key); }

    // The app's windows may have changed.
    public void Refresh()
    {
        if (!IsOpen) return;
        var slot = Slot();
        if (HasWindows(slot) && Fits(slot)) Open(slot);
        else Close();
    }

    public void Close()
    {
        timer.Stop();
        if (!IsOpen) return;
        IsOpen = stage.Pointer.Previewing = false;
        window.FadeOut();
        changed();
    }

    public void Dispose()
    {
        timer.Dispose();
        window.Dispose();
    }
}
