// Connects the panels to the dock and the desktop page: when they open, where they go and what they ask for.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

partial class DeskForm
{
    const string PanelPage = "/panel.html";
    PanelWindow panel;
    ShellStandIn shell;

    async void StartPanels()
    {
        if (panel != null || env == null) return;
        var made = panel = new PanelWindow
        {
            PlaceFor = PlacePanel,
            OnPanelButton = delegate(Point at) { return dock != null && dock.OpensPanel(at); },
            Setup = PanelSetup,
            OpenChanged = delegate { if (dock != null) dock.PanelChanged(); },
        };
        try
        {
            made.Tint(dock.Glass);
            var c = await made.LoadPage(env);
            if (panel != made) return; // the dock was switched off meanwhile
            Protect(c, PanelPage);
            c.WebMessageReceived += OnPanelMessage;
            c.Navigate(Origin + PanelPage);
            // From now on the Windows key opens Desk's Start, so not before it can.
            shell = new ShellStandIn(
                delegate(string kind) { BeginInvoke((Action)delegate { TogglePanel(kind); }); },
                delegate(string kind) { BeginInvoke((Action)delegate { if (panel != null) panel.OpenInstead(kind); }); },
                StartSwitcher());
        }
        catch (Exception problem)
        {
            Program.Log("panels " + problem);
            if (panel == made) StopPanels();
        }
    }

    void StopPanels()
    {
        if (shell != null) shell.Dispose();
        shell = null;
        StopSwitcher();
        if (panel == null) return;
        var old = panel;
        panel = null;
        old.TakeDown();
    }

    void TogglePanel(string kind)
    {
        if (dock == null) return;
        if (panel != null && shell != null) panel.Toggle(kind);
        else if (kind == "tray") dock.Peek();
        else Keys.Press(Keys.Windows, (byte)(kind == "quick" ? 'A' : kind == "notices" ? 'N' : 0)); // still loading: Windows' own
    }

    Dictionary<string, object> PanelSetup()
    {
        panel.DisplayScale = dock.DisplayScale;
        panel.Tint(dock.Glass);
        return new Dictionary<string, object>
        {
            { "glass", ColorTranslator.ToHtml(dock.Glass) },
            { "room", (int)(RoomAboveDock().Height / dock.DisplayScale) },
            { "dock", Math.Max(820, Math.Min(1040, (int)Math.Round(dock.Bar.Width / dock.DisplayScale))) },
            { "wall", WallpaperName() },
            { "twentyFour", dock.TwentyFour },
        };
    }

    Rectangle RoomAboveDock()
    {
        var screen = Screen.PrimaryScreen.Bounds;
        int gap = PanelWindow.GapAbove(dock.DisplayScale);
        return Rectangle.FromLTRB(screen.Left + gap, screen.Top + gap, screen.Right - gap, dock.Bar.Top - gap);
    }

    // Start in the middle, the hidden icons above their arrow, the others in line with the dock's right end.
    Rectangle PlacePanel(string kind, Size size)
    {
        var room = RoomAboveDock();
        int width = (int)Math.Round(size.Width * dock.DisplayScale), height = (int)Math.Round(size.Height * dock.DisplayScale);
        height = Math.Min(height, room.Height);
        int left = dock.Bar.Right - width;
        if (kind == "start") left = dock.Bar.Left + (dock.Bar.Width - width) / 2;
        if (kind == "tray") left = dock.MiddleOf(DockPart.HiddenIcons) - width / 2;
        left = Math.Max(room.Left, Math.Min(room.Right - width, left));
        return new Rectangle(left, room.Bottom - height, width, height);
    }

    /* ---------- messages from the panels ---------- */

    async void OnPanelMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (!IsPage(e.Source, PanelPage)) return;
        var from = panel;
        try
        {
            var message = from.Read(e.WebMessageAsJson);
            object value;
            message.TryGetValue("value", out value);
            string type = (string)message["type"];
            var answer = await Answer(type, value);
            if (answer != null) from.Send(type, answer);
        }
        catch (Exception problem) { Program.Log("panel message " + problem.Message); }
    }

    // Gives what to send back, or null for nothing.
    async Task<object> Answer(string type, object value)
    {
        string text = value as string ?? "";
        var parts = value as Dictionary<string, object>;
        switch (type)
        {
            case "ready": panel.PageLoaded(); break;
            case "size": panel.PageBuilt((string)parts["kind"], new Size(Convert.ToInt32(parts["width"]), Convert.ToInt32(parts["height"]))); break;
            case "close": panel.CloseUp(true); break;
            case "you": return StartMenu.You();
            case "apps": return await Sta<object>(delegate { return Apps.List(); });
            case "pins": return await StartMenu.Pins();
            case "savepins": StartMenu.SavePins(value); break;
            case "recent": return await Sta<object>(delegate { return Recent.List(); });
            case "openrecent":
                panel.CloseUp(false);
                arrivals.Expect();
                await Sta<object>(delegate { Recent.Open(text); return null; });
                break;
            case "launch":
                panel.CloseUp(false);
                Open(DockApps.LaunchUrl(text));
                break;
            case "runas":
                panel.CloseUp(false);
                if (Apps.Valid(text)) StartMenu.RunAsAdministrator(text);
                break;
            case "open":
                panel.CloseUp(false);
                arrivals.Expect();
                StartMenu.OpenAddress(text);
                break;
            case "power":
                panel.CloseUp(true);
                await StartMenu.Power(text);
                break;
            case "quick": return await QuickSettings.Read();
            case "control": await LaptopControls.Set((string)parts["what"], parts["to"] as string); break;
            case "networks": return await Task.Run(delegate { return WifiNetworks.List(); });
            case "join":
                string name = (string)parts["name"], password = parts["password"] as string;
                return await Task.Run(delegate { return WifiNetworks.Join(name, password); });
            case "bluetooth": return await BluetoothDevices.List();
            case "connect":
                var device = Guid.Parse((string)parts["id"]);
                bool on = (bool)parts["on"];
                await Task.Run(delegate { BluetoothSound.Switch(device, on); });
                break;
            case "outputs": return Sound.Outputs();
            case "playthrough": Sound.PlayThrough(text); break;
            case "project":
                panel.CloseUp(true);
                Keys.Press(Keys.Windows, (byte)'P');
                break;
            case "media": return await Media.Now(text) ?? false;
            case "mediakey": await Media.Press(parts["app"] as string, parts["key"] as string); break;
            case "tray": return shell.List();
            case "trayclick": shell.Click((string)parts["key"], (string)parts["button"], Cursor.Position); break;
            case "taskbar":
                panel.CloseUp(false);
                dock.Peek();
                break;
            case "notices": return await Notices.List();
            case "dismiss": Notices.Remove(((object[])((System.Collections.ArrayList)value).ToArray()).Select(Convert.ToUInt32)); break;
            case "agenda": Send("dockasks", new Dictionary<string, object> { { "what", "agenda" }, { "value", value } }); break;
            case "calendar":
                panel.CloseUp(false);
                OpenCalendar();
                break;
        }
        return null;
    }
}
