// Connects Desk's own Alt+Tab and Windows+Tab to the keys, the dock's icons and the setting.
using System;
using System.Drawing;
using System.IO;
using System.Linq;

partial class DeskForm
{
    static readonly string SwitcherFile = Path.Combine(Program.Data, "switcher.txt");
    SwitcherWindow switcher;
    SwitchKeys switchKeys;

    static bool SwitcherOn { get { return !File.Exists(SwitcherFile) || File.ReadAllText(SwitcherFile).Trim() != "off"; } }

    void SwitchSwitcher(bool on)
    {
        File.WriteAllText(SwitcherFile, on ? "on" : "off");
        if (switchKeys != null) switchKeys.On = on;
        Send("switcherstate", on);
    }

    // Comes and goes with the dock, like the other keys that Desk takes over.
    SwitchKeys StartSwitcher()
    {
        switcher = new SwitcherWindow
        {
            DisplayScale = delegate { return dock.DisplayScale; },
            Glass = delegate { return dock.Glass; },
            Wallpaper = delegate { return poster; },
            IconOf = delegate(IntPtr window) { return dock == null ? null : dock.IconOf(window); },
        };
        switchKeys = new SwitchKeys(delegate(SwitchAsk ask)
        {
            try { BeginInvoke((Action)delegate { AnswerSwitch(ask); }); }
            catch (InvalidOperationException) { } // Desk is closing
        });
        switchKeys.On = SwitcherOn;
        return switchKeys;
    }

    void AnswerSwitch(SwitchAsk ask)
    {
        if (switcher == null) return;
        try { switcher.Ask(ask); }
        catch (Exception problem) { Program.Log("switcher " + problem); }
        switchKeys.Answered();
    }

    void StopSwitcher()
    {
        if (switcher == null) return;
        switchKeys.On = false;
        switcher.Dispose();
        switcher = null;
    }
}
