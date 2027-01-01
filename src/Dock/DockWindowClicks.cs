// What a click on the dock does: open an app, bring one of its windows forward, or show a panel or a menu.
using System;
using System.Drawing;
using System.Windows.Forms;

partial class DockWindow
{
    void Press(DockSlot slot)
    {
        if (slot.App == null || slot.App.Windows.Count < 2) previews.Close();
        switch (slot.Part)
        {
            case DockPart.Start: act.TogglePanel("start"); break;
            case DockPart.Add: act.TellPage("add", null); break;
            case DockPart.Settings: act.TellPage("settings", null); break;
            case DockPart.HiddenIcons: act.TogglePanel("tray"); break;
            case DockPart.Status: act.TogglePanel("quick"); break;
            case DockPart.Clock:
            case DockPart.Notices: act.TogglePanel("notices"); break;
            case DockPart.Desktop: Keys.Press(Keys.Windows, (byte)'D'); break;
            case DockPart.App: PressApp(slot); break;
        }
    }

    void PressApp(DockSlot slot)
    {
        var app = slot.App;
        if (app.Windows.Count == 0) Launch(slot);
        else if (app.Windows.Count > 1 && previews.Open(slot)) return;
        else if (app.Windows.Count > 1) Open(new DockMenu(act, stage.Scale).ForWindows(app), Middle(slot), presence.Dismiss);
        // With Start open over it, a click asks for the app, not for it to go away.
        else if (!overPanel && app.Windows[0].Handle == AppWindows.InFront()) AppWindows.Minimize(app.Windows[0].Handle);
        else ShowWindow(app.Windows[0].Handle);
    }

    void ShowWindow(IntPtr window)
    {
        AppWindows.Show(window);
        presence.Dismiss(); // it goes once that window is in front, if they would overlap
    }

    void Launch(DockSlot slot)
    {
        var app = slot.App;
        if (app.OnPage)
        {
            act.TellPage("open", app.Key);
            return;
        }
        string address = app.Url.Length > 0 ? app.Url : app.AppId.Length > 0 ? DockApps.LaunchUrl(app.AppId) : "";
        if (address.Length == 0) return;
        stage.Jump(slot);
        act.ClosePanel();
        act.Open(address);
        presence.Dismiss();
        CheckShown();
    }

    static int Middle(DockSlot slot) { return slot.Area.X + slot.Area.Width / 2; }

    void Open(ContextMenuStrip menu, int middle, Action afterChoice = null)
    {
        menuOpen = true;
        previews.Close();
        Pointer.Over = null;
        stage.Refresh();
        var before = AppWindows.InFront();
        bool chosen = false;
        menu.ItemClicked += delegate { chosen = true; };
        menu.Closed += delegate
        {
            menuOpen = false;
            if (!chosen && AppWindows.InFront() == Handle) AppWindows.SetForegroundWindow(before);
            if (chosen && afterChoice != null) Later(afterChoice);
            Later(menu.Dispose);
        };
        // A menu closes when you click elsewhere only if its own program is in front.
        AppWindows.SetForegroundWindow(Handle);
        var at = new Point(stage.Bar.X + middle - menu.PreferredSize.Width / 2, stage.Bar.Y - stage.Layout.Px(8));
        menu.Show(at, ToolStripDropDownDirection.AboveRight);
    }
}
