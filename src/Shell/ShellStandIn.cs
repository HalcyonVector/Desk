// Runs the tray icons and the Windows key, each on a thread of its own. Other programs wait for an answer when they
// change an icon, so Desk being busy must never hold them up. The key can't share that thread: passing an icon on may
// wait for Explorer, and Windows stops asking a program that answers too late about a key.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using Timer = System.Windows.Forms.Timer;

class ShellStandIn : IDisposable
{
    readonly MessageThread tray, key;
    TrayIcons icons;

    // keyPressed: a key for one of Desk's panels. windowsOpened: Windows opened a panel of its own that Desk has too.
    public ShellStandIn(Action<string> keyPressed, Action<string> windowsOpened, SwitchKeys switching)
    {
        tray = new MessageThread("tray icons", ThreadPriority.Normal, delegate { return new Tray(this, windowsOpened); });
        key = new MessageThread("windows key", ThreadPriority.Highest, delegate { return new WindowsKey(keyPressed, switching); });
    }

    // Everything that lives on the tray's thread.
    class Tray : IDisposable
    {
        readonly ShellStandIn owner;
        readonly TrayIcons icons = new TrayIcons();
        readonly WindowsPanels panels;
        readonly Timer beat = new Timer { Interval = 1000 };

        public Tray(ShellStandIn owner, Action<string> windowsOpened)
        {
            this.owner = owner;
            panels = new WindowsPanels(windowsOpened);
            beat.Tick += delegate { icons.StayFirst(); };
            beat.Start();
            owner.icons = icons;
        }

        public void Dispose()
        {
            owner.icons = null;
            beat.Dispose();
            panels.Dispose();
            icons.Dispose();
        }
    }

    public List<Dictionary<string, object>> List()
    {
        var now = icons;
        return now == null ? new List<Dictionary<string, object>>() : now.List();
    }

    public void Click(string key, string button, Point at)
    {
        var now = icons;
        if (now != null) now.Click(key, button, at);
    }

    public void Dispose()
    {
        key.Dispose();
        tray.Dispose();
    }
}
