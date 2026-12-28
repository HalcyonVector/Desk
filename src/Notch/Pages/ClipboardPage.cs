// The last few things copied. A click copies one again.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.RegularExpressions;

class ClipboardPage : NotchPage
{
    const float CardWidth = 250, CardHeight = 54, Gap = 12;
    static readonly Color Paper = Color.FromArgb(238, 230, 214), OnPaper = Color.FromArgb(36, 32, 28);
    static readonly RectangleF ClearArea = new RectangleF(472, 54, 64, 28);

    readonly NotchClipboard clipboard;
    readonly Action stepAside;

    public ClipboardPage(NotchClipboard clipboard, Action stepAside)
    {
        this.clipboard = clipboard;
        this.stepAside = stepAside;
    }

    public override string Title { get { return "Clipboard"; } }
    public override string Glyph { get { return "\uE77F"; } }
    public override Color Accent { get { return Paper; } }

    public override float Height
    {
        get { return 94 + Math.Max(1, (clipboard.Copies.Count + 1) / 2) * (CardHeight + Gap) + 6; }
    }

    static RectangleF CardArea(int index)
    {
        float left = Side + index % 2 * (CardWidth + Gap), top = 94 + index / 2 * (CardHeight + Gap);
        return new RectangleF(left, top, CardWidth, CardHeight);
    }

    public override void AddButtons(List<NotchButton> all)
    {
        if (clipboard.Copies.Count == 0) return;
        Add(all, ClearArea, clipboard.Clear);
        for (int i = 0; i < clipboard.Copies.Count; i++)
        {
            var copy = clipboard.Copies[i];
            Add(all, CardArea(i), delegate
            {
                clipboard.CopyAgain(copy);
                stepAside();
            });
        }
    }

    public override void Draw(NotchPen pen)
    {
        if (clipboard.Copies.Count == 0)
        {
            var first = new RectangleF(24, 74, 512, 24);
            pen.Write("Nothing copied yet", pen.Strong, NotchPen.White, first, NotchPen.Middle);
            string where = "Text and pictures you copy show here until Desk closes";
            pen.Write(where, pen.Small, NotchPen.Quiet, new RectangleF(24, 98, 512, 20), NotchPen.Middle);
            return;
        }
        pen.Write("Click one to copy it again", pen.Text, NotchPen.Quiet, 24, 54, 400, 28);
        pen.Chip(ClearArea, "Clear", false);
        for (int i = 0; i < clipboard.Copies.Count; i++) DrawCard(pen, clipboard.Copies[i], CardArea(i));
    }

    static void DrawCard(NotchPen pen, NotchCopy copy, RectangleF area)
    {
        pen.Fill(area, 8, pen.IsOver(area) ? NotchPen.White : Paper); // slips of paper
        if (copy.Text == null)
        {
            pen.Picture(copy.Small, new RectangleF(area.X + 7, area.Y + 7, 40, 40), 4);
            pen.Write("Picture", pen.Text, OnPaper, area.X + 60, area.Y + 8, 178, 20);
            int minutes = (int)(DateTime.Now - copy.When).TotalMinutes;
            string when = minutes < 1 ? "just now" : minutes < 60 ? minutes + " min ago" : minutes / 60 + " h ago";
            pen.Write("Copied " + when, pen.Small, Color.FromArgb(190, OnPaper), area.X + 60, area.Y + 27, 178, 18);
            return;
        }
        string start = copy.Text.Substring(0, Math.Min(300, copy.Text.Length)).Trim();
        var inside = new RectangleF(area.X + 14, area.Y + 6, area.Width - 26, area.Height - 12);
        pen.Write(Regex.Replace(start, @"\s+", " "), pen.Text, OnPaper, inside, NotchPen.Paragraph);
    }
}
