// The pointer on the notch: clicks, sliders, the wheel, and files dragged in and out.
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class NotchWindow
{
    const float WheelStep = .04f;
    static readonly TimeSpan StaysAfterDrop = TimeSpan.FromSeconds(2.5);

    NotchButton over, pressed;
    Point pressedAt;
    bool draggingOut, openedByDrag;
    DateTime closeAt = DateTime.MaxValue;

    // Held: the button is down on a slider or a file, so letting go elsewhere is not a click elsewhere.
    bool Held { get { return pressed != null || draggingOut || pages.Shelf.Dropping; } }

    // The place on the notch, in units at 100%.
    PointF OnNotch()
    {
        var pointer = Cursor.Position;
        return new PointF((pointer.X - Place.X) / scale, (pointer.Y - Place.Y) / scale);
    }

    NotchButton ButtonHere()
    {
        if (open) return pages.ButtonAt(OnNotch());
        bool dismiss = motion.Face == NotchFace.Notice && NotchPainter.Dismiss.Area.Contains(OnNotch());
        return dismiss ? NotchPainter.Dismiss : null;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (pressed != null && pressed.Slide != null)
        {
            Slide(pressed);
            return;
        }
        if (pressed != null && pressed.Files != null && Moved())
        {
            DragOut(pressed.Files());
            return;
        }
        bool was = hover;
        hover = true;
        LookUnder(!was);
    }

    bool Moved()
    {
        var pointer = Cursor.Position;
        int far = SystemInformation.DragSize.Width + 2;
        return Math.Abs(pointer.X - pressedAt.X) > far || Math.Abs(pointer.Y - pressedAt.Y) > far;
    }

    // The page can change while the pointer rests, so this is also asked after a click.
    void LookUnder(bool must)
    {
        var before = over;
        over = ButtonHere();
        Cursor = open && over == null ? Cursors.Default : Cursors.Hand;
        bool same = before == null ? over == null : over != null && before.Area == over.Area;
        if (!same || must) Refresh(true);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        if (pressed != null) return; // the slider is still being held
        hover = false;
        over = null;
        Refresh(true);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || !open) return;
        pressed = ButtonHere();
        pressedAt = Cursor.Position;
        if (pressed != null && pressed.Slide != null) Slide(pressed);
    }

    void Slide(NotchButton slider)
    {
        float share = (OnNotch().X - slider.Rail.X) / slider.Rail.Width;
        slider.Slide(Math.Max(0, Math.Min(1, share)));
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        var slider = open ? ButtonHere() : null;
        if (slider == null || slider.Slide == null) return;
        float moved = slider.Now + Math.Sign(e.Delta) * WheelStep;
        slider.Slide(Math.Max(0, Math.Min(1, moved)));
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        var from = pressed;
        pressed = null;
        if (e.Button == MouseButtons.Right) OpenMenu();
        else if (e.Button != MouseButtons.Left) return;
        else if (open) Release(from);
        else if (news.Notices.Count > 0) AnswerNotice(ButtonHere() == null);
        else Open();
    }

    // It counts as a click only when the button goes down and up in the same place.
    void Release(NotchButton from)
    {
        var here = ButtonHere();
        if (from != null && here != null && from.Area == here.Area && here.Click != null) here.Click();
        if (open) LookUnder(true);
    }

    void OpenMenu()
    {
        menuOpen = true;
        var before = AppWindows.InFront();
        var menu = new DockMenu(null, scale).ForNotch(act);
        menu.Closed += delegate
        {
            menuOpen = false;
            Pressed(1);
            if (AppWindows.InFront() == Handle) AppWindows.SetForegroundWindow(before);
            BeginInvoke((Action)menu.Dispose);
        };
        AppWindows.SetForegroundWindow(Handle); // or the menu would stay when you click elsewhere
        menu.Show(new Point(Cursor.Position.X, Place.Bottom + (int)(6 * scale)), ToolStripDropDownDirection.BelowRight);
    }

    /* ---------- files ---------- */

    // Only copies are offered, so a file on the shelf can never be moved away from its folder by accident.
    void DragOut(string[] files)
    {
        pressed = null;
        draggingOut = true;
        try { DoDragDrop(new DataObject(DataFormats.FileDrop, files), DragDropEffects.Copy | DragDropEffects.Link); }
        finally
        {
            draggingOut = false;
            Pressed(1); // forget the click that let it go
            pages.Files.Read();
            LookUnder(true);
        }
    }

    protected override void OnDragEnter(DragEventArgs e)
    {
        if (draggingOut || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        e.Effect = Accepted(e);
        if (!open)
        {
            openedByDrag = true;
            Open();
        }
        pages.Shelf.Dropping = true;
        pages.Choose(pages.IndexOf(pages.Shelf));
        Refresh(true);
    }

    protected override void OnDragOver(DragEventArgs e)
    {
        if (pages.Shelf.Dropping) e.Effect = Accepted(e);
    }

    // Never "move": the program the file comes from would delete it.
    static DragDropEffects Accepted(DragEventArgs e)
    {
        bool link = (e.AllowedEffect & DragDropEffects.Link) != 0;
        return link ? DragDropEffects.Link : e.AllowedEffect & DragDropEffects.Copy;
    }

    protected override void OnDragLeave(EventArgs e)
    {
        if (!pages.Shelf.Dropping) return;
        pages.Shelf.Dropping = false;
        if (openedByDrag) Close(false);
        openedByDrag = false;
        Refresh(true);
    }

    protected override void OnDragDrop(DragEventArgs e)
    {
        if (!pages.Shelf.Dropping) return;
        pages.Shelf.Dropping = false;
        var files = e.Data.GetData(DataFormats.FileDrop) as string[];
        if (files != null) pages.Shelf.Drop(files);
        if (openedByDrag) closeAt = DateTime.Now + StaysAfterDrop;
        openedByDrag = false;
        Pressed(1);
        Refresh(true);
    }

    /* ---------- clicks elsewhere ---------- */

    bool ClickedElsewhere()
    {
        bool clicked = Pressed(1) | Pressed(2); // both are asked, so neither is remembered
        return clicked && !Held && !Place.Contains(Cursor.Position);
    }

    // Whether a mouse button has gone down since this was last asked.
    static bool Pressed(int button) { return (GetAsyncKeyState(button) & 0x8001) != 0; }

    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
}
