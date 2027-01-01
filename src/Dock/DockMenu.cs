// The dock's right-click menus, and the list of windows for an app that has several open.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// What the dock asks the rest of Desk to do.
class DockActions
{
    public Action<string> Open; // an address or an installed app
    public Action<string, object> TellPage;
    public Action<string> TogglePanel; // start, tray, quick or notices
    public Func<bool> PanelOpen, StartOpen;
    public Action ClosePanel, LeaveStart; // leaving Start goes back to the window you were using
    public Action<IntPtr> Called; // a window asks for attention
    public Action UseWindowsTaskbar;
    public Action TurnOffDesk;
}

class DockMenu
{
    static readonly Color Back = Color.FromArgb(28, 34, 38), Over = Color.FromArgb(54, 62, 67), Line = Color.FromArgb(62, 70, 75);
    readonly DockActions act;
    readonly float scale;

    public DockMenu(DockActions act, float scale)
    {
        this.act = act;
        this.scale = scale;
    }

    public ContextMenuStrip ForApp(DockApp app)
    {
        var menu = Empty();
        AddWindows(menu, app);
        if (app.Windows.Count > 0) menu.Items.Add(new ToolStripSeparator());
        string launch = app.Url.Length > 0 ? app.Url : app.AppId.Length > 0 ? DockApps.LaunchUrl(app.AppId) : "";
        if (launch.Length > 0 && !app.OnPage) Add(menu, app.Windows.Count > 0 ? "Open another window" : "Open", delegate { act.Open(launch); });
        if (app.Kept) Add(menu, "Remove from the dock", delegate { act.TellPage("remove", app.Key); });
        else if (app.AppId.Length > 0)
            Add(menu, "Keep on the dock", delegate { act.TellPage("keep", new { id = app.AppId, name = app.Name }); });
        if (app.Windows.Count > 0)
            Add(menu, app.Windows.Count == 1 ? "Close window" : "Close all windows", delegate { app.Windows.ForEach(window => AppWindows.Close(window.Handle)); });
        return menu;
    }

    public ContextMenuStrip ForWindows(DockApp app)
    {
        var menu = Empty();
        AddWindows(menu, app);
        return menu;
    }

    public ContextMenuStrip ForDock()
    {
        var menu = Empty();
        Add(menu, "Add apps or widgets", delegate { act.TellPage("add", null); });
        Add(menu, "Desk settings", delegate { act.TellPage("settings", null); });
        menu.Items.Add(new ToolStripSeparator());
        Add(menu, "Task Manager", delegate { Process.Start("taskmgr"); });
        Add(menu, "Use the Windows taskbar", act.UseWindowsTaskbar);
        Add(menu, "Turn off Desk", act.TurnOffDesk);
        return menu;
    }

    public ContextMenuStrip ForNotch(NotchActions notch)
    {
        var menu = Empty();
        Add(menu, "Open the calendar", notch.OpenCalendar);
        Add(menu, "Desk settings", delegate { notch.TellPage("settings", null); });
        Add(menu, "Turn off the notch", notch.TurnOff);
        return menu;
    }

    static void AddWindows(ContextMenuStrip menu, DockApp app)
    {
        foreach (var window in app.Windows)
        {
            var handle = window.Handle;
            string title = AppWindows.TitleOf(handle);
            Add(menu, title.Length > 48 ? title.Substring(0, 47).TrimEnd() + "\u2026" : title, delegate { AppWindows.Show(handle); });
        }
    }

    static void Add(ContextMenuStrip menu, string text, Action click)
    {
        var item = new ToolStripMenuItem(text.Replace("&", "&&")) { ForeColor = Color.White, Padding = new Padding(4, 5, 4, 5) };
        item.Click += delegate { click(); };
        menu.Items.Add(item);
    }

    ContextMenuStrip Empty()
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false, BackColor = Back, Renderer = new Look() };
        menu.Font = new Font("Segoe UI", 13.5f * scale, GraphicsUnit.Pixel);
        menu.HandleCreated += delegate
        {
            menu.Items[0].Margin = new Padding(0, 5, 0, 0);
            menu.Items[menu.Items.Count - 1].Margin = new Padding(0, 0, 0, 5);
            int round = 2;
            DwmSetWindowAttribute(menu.Handle, 33, ref round, 4);
        };
        return menu;
    }

    class Look : ToolStripProfessionalRenderer
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(Back); }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var area = new Rectangle(2, 0, e.Item.Width - 4, e.Item.Height);
            if (e.Item.Selected) using (var fill = new SolidBrush(Over)) e.Graphics.FillRectangle(fill, area);
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextRectangle = new Rectangle(e.TextRectangle.X, 0, e.TextRectangle.Width, e.Item.Height);
            e.TextFormat = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
            base.OnRenderItemText(e);
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using (var pen = new Pen(Line)) e.Graphics.DrawLine(pen, 12, e.Item.Height / 2, e.Item.Width - 12, e.Item.Height / 2);
        }
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int what, ref int value, int size);
}
