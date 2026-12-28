using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

// The tray icon: click it to switch between Desk and the normal desktop. The choice is remembered.
class Switch : ApplicationContext
{
    readonly NotifyIcon tray = new NotifyIcon();
    readonly Control ui = new Control();
    DeskForm desk;

    public Switch(EventWaitHandle turnOn)
    {
        ui.CreateControl();
        var handle = ui.Handle; // makes BeginInvoke usable
        Set(Program.WantsOn); // before the tray icon, which can wait for the taskbar
        tray.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        var on = new ToolStripMenuItem("Desk is on", null, delegate { Flip(); });
        var match = new ToolStripMenuItem("Match the Windows wallpaper", null, delegate { WindowsWallpaper.Turn(!WindowsWallpaper.On); });
        var auto = new ToolStripMenuItem("Start when I sign in", null, delegate { Autostart.Change(!Autostart.Enabled()); if (desk != null) desk.SendAutostart(); });
        var reload = new ToolStripMenuItem("Reload", null, delegate { Set(false); Set(true); });
        var dock = new ToolStripMenuItem("Replace the Windows taskbar", null, delegate { if (desk != null) desk.SwitchDock(!desk.DockOn); });
        var notch = new ToolStripMenuItem("Notch at the top of the screen", null, delegate { if (desk != null) desk.SwitchNotch(!desk.NotchOn); });
        var menu = new ContextMenuStrip();
        menu.Items.AddRange(new ToolStripItem[] { on, dock, notch, auto, match, reload, new ToolStripSeparator(), new ToolStripMenuItem("Exit", null, delegate { Exit(); }) });
        menu.Opening += delegate { on.Checked = desk != null; auto.Checked = Autostart.Enabled(); match.Checked = WindowsWallpaper.On; dock.Enabled = desk != null; dock.Checked = desk != null && desk.DockOn; notch.Enabled = desk != null; notch.Checked = desk != null && desk.NotchOn; reload.Enabled = desk != null; };
        tray.ContextMenuStrip = menu;
        tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Flip(); };
        ThreadPool.RegisterWaitForSingleObject(turnOn, delegate { ui.BeginInvoke((Action)delegate { Set(true); }); }, null, -1, false);
        tray.Visible = true;
        Program.Mark("tray");
    }

    void Flip() { bool on = desk == null; Set(on); if (!on) WindowsWallpaper.Restore(); }

    void Set(bool on)
    {
        if (on && desk == null)
        {
            desk = new DeskForm();
            desk.TurnOff += delegate { ui.BeginInvoke((Action)delegate { Set(false); WindowsWallpaper.Restore(); }); };
            desk.Lost += delegate { tray.Visible = false; };
            desk.Show();
        }
        else if (!on && desk != null)
        {
            var old = desk;
            desk = null;
            old.TakeDown();
        }
        tray.Text = desk != null ? "Desk is on. Click to turn it off" : "Desk is off. Click to turn it on";
        try { File.WriteAllText(Program.StateFile, desk != null ? "on" : "off"); } catch (IOException) { }
    }

    void Exit()
    {
        WindowsWallpaper.Restore();
        if (desk != null) { desk.TakeDown(); desk = null; } // the remembered choice stays as it was
        tray.Visible = false;
        ExitThread();
    }
}
