// Connects the dock to the desktop page: turning it on and off, and what each tells the other.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows.Forms;

partial class DeskForm
{
    const int TaskbarHeight = 48, DockRoom = 82; // what reminders stay clear of, at 100%
    readonly Arrivals arrivals = new Arrivals();
    DockWindow dock;

    public bool DockOn { get { return dock != null; } }

    void StartDock()
    {
        if (DockApps.WantedOn()) ShowDock();
        else WindowsTaskbar.Restore(); // still hidden when the laptop lost power
    }

    public void SwitchDock(bool on)
    {
        DockApps.SaveOn(on);
        if (on) ShowDock();
        else HideDock();
        Send("dockstate", on);
    }

    void ShowDock()
    {
        if (dock != null) return;
        dock = new DockWindow(new DockActions
        {
            Open = Open,
            TellPage = TellPage,
            TogglePanel = TogglePanel,
            PanelOpen = delegate { return panel != null && panel.IsOpen; },
            StartOpen = delegate { return panel != null && panel.Kind == "start"; },
            LeaveStart = delegate { if (panel != null) panel.CloseUp(true); },
            Called = arrivals.Called,
            ClosePanel = delegate { if (panel != null) panel.CloseUp(false); },
            UseWindowsTaskbar = delegate { BeginInvoke((Action)delegate { SwitchDock(false); }); },
            TurnOffDesk = delegate { TurnOff(); },
        });
        dock.Show();
        if (poster != null) dock.TakeColour(poster);
        if (ready) StartPanels();
        ReminderCard.Clear = DockRoom;
    }

    void HideDock()
    {
        if (dock == null) return;
        StopPanels();
        var old = dock;
        dock = null;
        old.TakeDown();
        ReminderCard.Clear = TaskbarHeight;
    }

    // The page's apps, icons and clock style changed.
    void SetDock(Dictionary<string, object> setup)
    {
        setup["on"] = DockOn;
        DockApps.Save(setup);
        if (dock == null) return;
        dock.TwentyFour = (bool)setup["twentyFour"];
        dock.Reload();
    }

    // Adding apps, settings and Desk's own tiles open on the page, so the desktop comes forward first.
    void TellPage(string what, object value)
    {
        if (panel != null) panel.CloseUp(false);
        if (what == "settings") value = !OnDesktop(); // coming from a window, it opens even if it was left open
        if (what == "add" || what == "settings" || what == "open") ShowDesktop();
        Send("dockasks", new Dictionary<string, object> { { "what", what }, { "value", value } });
    }

    static bool OnDesktop() { return DockPresence.IsDesktop(AppWindows.InFront()); }

    void ShowDesktop()
    {
        if (!OnDesktop()) AppWindows.MinimizeAll();
    }
}
