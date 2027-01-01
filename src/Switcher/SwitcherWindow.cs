// Desk's own Alt+Tab and Windows+Tab. Alt+Tab shows a strip of the open windows for as long as Alt is held and never
// takes the keyboard. Windows+Tab spreads all windows over the screen, takes the keyboard, and finds them by name.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Key = System.Windows.Forms.Keys; // Desk has a class called Keys too

partial class SwitcherWindow : Form
{
    const int Patience = 110; // milliseconds: letting go of Alt sooner switches without showing anything
    const int Look = 150; // milliseconds between looks at which windows are still there

    enum State { Closed, Waiting, Strip, Grid, Leaving }

    readonly Timer reveal = new Timer { Interval = Patience }, watch = new Timer { Interval = Look };
    readonly FlyingPicture flying = new FlyingPicture();
    readonly SwitchIcons icons;
    readonly FrameClock clock;
    List<SwitchCard> all = new List<SwitchCard>(), cards = new List<SwitchCard>(); // cards: those that match the search
    State state = State.Closed;
    SwitchCard chosen;
    IntPtr before; // the window that was in front
    string search = "";

    public Func<IntPtr, Bitmap> IconOf { set { icons.IconOf = value; } }

    public SwitcherWindow()
    {
        Text = "Desk window switcher";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        Opacity = 0;
        var handle = Handle; // the pictures belong to it
        icons = new SwitchIcons(this);
        clock = new FrameClock(this, Frame);
        reveal.Tick += delegate { ShowStrip(); };
        watch.Tick += delegate { Check(); };
    }

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get
        {
            var setup = base.CreateParams;
            setup.ExStyle |= 0x08000000 | Native.WS_EX_TOOLWINDOW | 0x8; // no activation, not in Alt+Tab, on top
            return setup;
        }
    }

    /* ---------- what was asked with the keys ---------- */

    public void Ask(SwitchAsk ask)
    {
        switch (ask)
        {
            case SwitchAsk.Overview:
                if (state == State.Grid) End(null);
                else ShowGrid();
                break;
            case SwitchAsk.Next:
            case SwitchAsk.Back:
                if (state == State.Closed || state == State.Leaving) StartStrip();
                Step(ask == SwitchAsk.Next ? 1 : -1);
                break;
            case SwitchAsk.Above: StepRow(-1); break;
            case SwitchAsk.Below: StepRow(1); break;
            case SwitchAsk.CloseWindow: if (chosen != null) AppWindows.Close(chosen.Window); break;
            case SwitchAsk.Cancel: End(null); break;
            // Letting go of Alt says nothing while Windows+Tab is open.
            case SwitchAsk.Choose: if (state == State.Waiting || state == State.Strip) End(chosen); break;
        }
    }

    void Gather()
    {
        Finish();
        before = AppWindows.InFront();
        // Windows lists them from front to back. One that always stays on top isn't the one you used last.
        all = AppWindows.List()
            .OrderBy(window => window.Handle == before ? 0 : AppWindows.IsOnTop(window.Handle) ? 2 : 1)
            .Select(window => new SwitchCard
            {
                Window = window.Handle,
                Title = window.Title,
                Minimized = Native.IsIconic(window.Handle),
            })
            .ToList();
        cards = all.ToList();
        chosen = cards.Find(card => card.Window == before);
        search = "";
    }

    void StartStrip()
    {
        Gather();
        if (cards.Count == 0) return;
        state = State.Waiting;
        reveal.Start();
        watch.Start();
    }

    /* ---------- which window is chosen ---------- */

    void Step(int by)
    {
        if (cards.Count == 0 || state == State.Leaving || state == State.Closed) return;
        int at = cards.IndexOf(chosen);
        if (at < 0 && by < 0) at = 0;
        ChooseCard(cards[(at + by + cards.Count) % cards.Count]);
    }

    // The nearest one in the row above or below.
    void StepRow(int by)
    {
        if (chosen == null || state != State.Strip && state != State.Grid) return;
        var others = cards.Where(card => Math.Sign(card.Cell.Y - chosen.Cell.Y) == by);
        int middle = chosen.Cell.X + chosen.Cell.Width / 2;
        var next = others.OrderBy(card => Math.Abs(card.Cell.Y - chosen.Cell.Y))
            .ThenBy(card => Math.Abs(card.Cell.X + card.Cell.Width / 2 - middle)).FirstOrDefault();
        if (next != null) ChooseCard(next);
    }

    void ChooseCard(SwitchCard card)
    {
        if (card == chosen) return;
        chosen = card;
        if (state == State.Strip) Invalidate(NameLine);
        clock.Start(); // the mark slides over to it
    }

    void Search(string wanted)
    {
        search = wanted;
        cards = all.Where(card => Matches(card, wanted.Trim())).ToList();
        if (!cards.Contains(chosen)) chosen = cards.FirstOrDefault();
        ArrangeGrid();
        Glide();
    }

    static bool Matches(SwitchCard card, string wanted)
    {
        return card.Title.IndexOf(wanted, StringComparison.CurrentCultureIgnoreCase) >= 0;
    }

    /* ---------- while it is open ---------- */

    void Check()
    {
        // Another program can keep the key from Desk, and then nothing else would say that Alt was let go.
        if ((state == State.Waiting || state == State.Strip) && !SwitchKeys.AltIsDown)
        {
            End(chosen);
            return;
        }
        var gone = all.Where(card => !Native.IsWindowVisible(card.Window)).ToList();
        if (gone.Count == 0 || state == State.Leaving) return;
        int at = cards.IndexOf(chosen);
        foreach (var card in gone)
        {
            all.Remove(card);
            cards.Remove(card);
            card.Dispose();
        }
        if (!cards.Contains(chosen)) chosen = cards.Count == 0 ? null : cards[Math.Min(Math.Max(at, 0), cards.Count - 1)];
        if (state == State.Grid) ArrangeGrid();
        else if (cards.Count == 0) End(null);
        else if (state == State.Strip) ArrangeStrip();
        Glide();
    }

    // card: the window to go to, or null to stay where you were.
    void End(SwitchCard card)
    {
        if (state == State.Closed || state == State.Leaving) return;
        reveal.Stop();
        watch.Stop();
        var was = state;
        state = State.Leaving;
        if (was == State.Waiting) Finish();
        else if (was == State.Grid) SpreadBack(card);
        else
        {
            if (card != null && !card.Minimized && card.Window != before && DockStage.AnimationsOn()) Fly(card);
            clock.Start();
        }
        if (card != null) AppWindows.Show(card.Window);
        else if (was == State.Grid) AppWindows.SetForegroundWindow(before);
    }

    void Finish()
    {
        reveal.Stop();
        watch.Stop();
        clock.Stop();
        Opacity = shown = 0;
        Hide();
        icons.Hide();
        foreach (var card in all) card.Dispose();
        all.Clear();
        cards.Clear();
        chosen = null;
        state = State.Closed;
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        if (state != State.Grid || Environment.TickCount - openedAt < 300) return; // still coming forward
        state = State.Leaving; // something else came to the front, and stays there
        watch.Stop();
        clock.Start();
    }

    /* ---------- the keyboard and the pointer ---------- */

    protected override bool ProcessCmdKey(ref Message message, Key keys)
    {
        if (state != State.Grid) return base.ProcessCmdKey(ref message, keys);
        switch (keys)
        {
            case Key.Escape:
                if (search.Length > 0) Search("");
                else End(null);
                return true;
            case Key.Enter: End(chosen); return true;
            case Key.Left: Step(-1); return true;
            case Key.Right: Step(1); return true;
            case Key.Up: StepRow(-1); return true;
            case Key.Down: StepRow(1); return true;
            case Key.Delete: Ask(SwitchAsk.CloseWindow); return true;
            case Key.Alt | Key.F4: End(null); return true;
            case Key.Back: if (search.Length > 0) Search(search.Substring(0, search.Length - 1)); return true;
            default: return base.ProcessCmdKey(ref message, keys);
        }
    }

    protected override void OnKeyPress(KeyPressEventArgs e)
    {
        base.OnKeyPress(e);
        bool starts = search.Length == 0 && e.KeyChar == ' ';
        if (state == State.Grid && !char.IsControl(e.KeyChar) && !starts) Search(search + e.KeyChar);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (Cursor.Position == pointerWas) return; // it opened underneath the pointer
        pointerWas = Point.Empty;
        PointAt(e.Location);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (state != State.Strip && state != State.Grid) return;
        PointAt(e.Location);
        var card = cards.Find(one => one.Cell.Contains(e.Location));
        if (card != null && (e.Button == MouseButtons.Middle || e.Button == MouseButtons.Left && overClose)) AppWindows.Close(card.Window);
        else if (card != null && e.Button == MouseButtons.Left) End(card);
        else if (state == State.Grid && DesktopsButton.Contains(e.Location)) ShowDesktops();
        else if (state == State.Grid && card == null) End(null);
    }

    // Windows lets no other program arrange its virtual desktops, so its own view is one click away.
    void ShowDesktops()
    {
        Finish();
        AppWindows.SetForegroundWindow(before);
        WindowsKey.PressWith((byte)Key.Tab);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x21) // clicked: the strip doesn't come to the front
        {
            m.Result = (IntPtr)3;
            return;
        }
        base.WndProc(ref m);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Finish();
            reveal.Dispose();
            watch.Dispose();
            clock.Dispose();
            flying.Dispose();
            icons.Dispose();
            DisposeLook();
        }
        base.Dispose(disposing);
    }
}
