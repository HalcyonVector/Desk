// The card in the bottom right corner. Desk draws its own, so reminders still appear when
// Windows notifications are off. Alerts about the laptop use it too. It never takes the keyboard away from what you are doing.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class ReminderCard : Form
{
    static readonly List<ReminderCard> open = new List<ReminderCard>();
    public static int Clear = 48; // room kept at the bottom of the screen for the taskbar or the dock
    static readonly Color Back = Color.FromArgb(16, 25, 28), Mint = Color.FromArgb(142, 224, 203);
    static readonly TimeSpan Stays = TimeSpan.FromSeconds(12); // while you can see it, the same as in the notch
    static readonly TimeSpan Waits = TimeSpan.FromMinutes(10); // for you to come back
    const int Travel = 56; // at 100%
    readonly DateTime since = DateTime.Now;
    readonly Timer life = new Timer { Interval = 1000 };
    readonly FrameClock clock;
    const float ComesIn = .22f, Leaves = .26f; // seconds
    TimeSpan shown;
    Point home; // where it stands once it has come in
    float here; // 0 out of sight, 1 in place
    bool leaving;
    readonly float scale;
    readonly Font big, small, mark;

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int what, ref int value, int size);
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);

    // Presenting, or in a full-screen game that nothing can be drawn over: wait.
    public static bool MustWait { get { int s; return SHQueryUserNotificationState(out s) == 0 && (s == 3 || s == 4); } }

    // over: gives true once it is no longer news, and then the card leaves by itself.
    public static void Pop(string title, string note, Action clicked, Color colour = default(Color), Func<bool> over = null)
    {
        if (open.Count >= 4) open[0].GoAway();
        new ReminderCard(title, note, clicked, colour.IsEmpty ? Mint : colour, over ?? delegate { return false; }).Show();
        Program.Log("reminder shown");
    }

    public static void CloseAll() { foreach (var c in open.ToArray()) c.Close(); }

    ReminderCard(string title, string note, Action clicked, Color colour, Func<bool> over)
    {
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
        Text = "Desk reminder";
        AccessibleRole = AccessibleRole.Alert;
        AccessibleName = title + ". " + note;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Back;
        ForeColor = Color.White;
        big = new Font("Segoe UI Semibold", Px(16), GraphicsUnit.Pixel);
        small = new Font("Segoe UI", Px(13.5f), GraphicsUnit.Pixel);
        mark = new Font("Segoe UI", Px(18), GraphicsUnit.Pixel);

        int w = Px(360), left = Px(22), text = w - left - Px(52);
        var flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
        int h1 = Math.Min(TextRenderer.MeasureText(title, big, new Size(text, 0), flags).Height, Px(46));
        int h2 = note.Length == 0 ? 0 : Math.Min(TextRenderer.MeasureText(note, small, new Size(text, 0), flags).Height, Px(96));
        Size = new Size(w, Px(18) + h1 + (h2 > 0 ? Px(4) + h2 : 0) + Px(18));

        var bar = new Panel { BackColor = colour, Bounds = new Rectangle(0, 0, Px(4), Height) };
        var a = Line(title, big, Color.White, new Rectangle(left, Px(18), text, h1));
        var b = Line(note, small, Color.FromArgb(196, 206, 208), new Rectangle(left, Px(22) + h1, text, h2));
        var x = new Button { Text = "\u00d7", AccessibleName = "Close", Font = mark, FlatStyle = FlatStyle.Flat, ForeColor = Color.White, BackColor = Back, TabStop = false, Bounds = new Rectangle(w - Px(44), Px(8), Px(36), Px(36)), Cursor = Cursors.Hand };
        x.FlatAppearance.BorderSize = 0;
        x.FlatAppearance.MouseOverBackColor = Color.FromArgb(38, 50, 54);
        x.FlatAppearance.MouseDownBackColor = Color.FromArgb(52, 66, 70);
        x.Click += delegate { GoAway(); };
        Controls.AddRange(new Control[] { bar, a, b, x });
        foreach (Control c in new Control[] { this, bar, a, b }) { c.Cursor = Cursors.Hand; c.Click += delegate { if (GoAway()) clicked(); }; }
        life.Tick += delegate { Count(over); };
        life.Start();
        open.Add(this);
        here = DockStage.AnimationsOn() ? 0 : 1;
        Opacity = here;
        Arrange();
        clock = new FrameClock(this, Glide);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (here < 1) clock.Start();
    }

    // Gives false when it was already leaving.
    bool GoAway()
    {
        if (leaving) return false;
        leaving = true;
        life.Stop();
        open.Remove(this);
        if (DockStage.AnimationsOn()) clock.Start();
        else Close();
        return true;
    }

    // In from the edge of the screen, and back out to it.
    void Glide(float seconds)
    {
        here = Math.Max(0, Math.Min(1, here + seconds / (leaving ? -Leaves : ComesIn)));
        Opacity = here;
        Stand();
        if (here < 1 && here > 0) return;
        clock.Stop();
        if (leaving) Close();
    }

    void Stand()
    {
        float away = 1 - here;
        Location = new Point(home.X + (int)Math.Round(away * away * Px(Travel)), home.Y);
    }

    // The pointer resting on it holds it.
    void Count(Func<bool> over)
    {
        if (!Bounds.Contains(Cursor.Position) && Presence.IsHere) shown += TimeSpan.FromMilliseconds(life.Interval);
        if (shown > Stays || DateTime.Now - since > Waits || over()) GoAway();
    }

    int Px(float n) { return (int)Math.Round(n * scale); }
    static Label Line(string text, Font font, Color color, Rectangle at)
    {
        return new Label { Text = text, Font = font, ForeColor = color, Bounds = at, AutoEllipsis = true, UseMnemonic = false };
    }

    // The newest card sits lowest, clear of the taskbar even when it hides itself.
    static void Arrange()
    {
        var screen = Screen.PrimaryScreen;
        int y = Math.Min(screen.WorkingArea.Bottom, screen.Bounds.Bottom - (open.Count > 0 ? open[0].Px(Clear) : 0));
        for (int i = open.Count - 1; i >= 0; i--)
        {
            var c = open[i];
            y -= c.Height + c.Px(12);
            c.home = new Point(screen.WorkingArea.Right - c.Width - c.Px(16), y);
            c.Stand();
        }
    }

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get { var p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x80 | 0x8; p.ClassStyle |= 0x20000; return p; } // no activation, no Alt+Tab, on top, shadow
    }
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int round = 2;
        DwmSetWindowAttribute(Handle, 33, ref round, 4);
    }
    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        base.OnFormClosed(e);
        open.Remove(this);
        clock.Dispose();
        life.Dispose(); big.Dispose(); small.Dispose(); mark.Dispose();
        Arrange();
    }
}
