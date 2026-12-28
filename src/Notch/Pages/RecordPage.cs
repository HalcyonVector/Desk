// Recording the screen, and the last video that was made.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;

class RecordPage : NotchPage
{
    static readonly RectangleF Finder = new RectangleF(24, 60, 208, 117), Round = new RectangleF(100, 90, 56, 56);
    static readonly RectangleF Last = new RectangleF(256, 141, 232, 36), Folder = new RectangleF(496, 141, 40, 36);

    readonly RecorderLink recorder;
    readonly Action stepAside;

    public RecordPage(RecorderLink recorder, Action stepAside)
    {
        this.recorder = recorder;
        this.stepAside = stepAside;
    }

    public override string Title { get { return "Record"; } }
    public override string Glyph { get { return "\uE7C8"; } }
    public override float Height { get { return 200; } }
    public override Color Accent { get { return NotchPen.Red; } }

    public override string Moving()
    {
        return recorder.Running ? ((int)(DateTime.Now - recorder.Since).TotalSeconds).ToString() : "";
    }

    bool HasLast { get { return recorder.LastFile != null && !recorder.Busy && File.Exists(recorder.LastFile); } }

    public override void AddButtons(List<NotchButton> all)
    {
        Add(all, Round, Press);
        if (!HasLast) return;
        string file = recorder.LastFile;
        all.Add(new NotchButton
        {
            Area = Last,
            Click = delegate { Go(file, ""); },
            Files = delegate { return new[] { file }; },
        });
        Add(all, Folder, delegate { ShowInFolder(file); });
    }

    void ShowInFolder(string file) { Go("explorer.exe", "/select,\"" + file + "\""); }

    void Press()
    {
        if (recorder.Busy)
        {
            recorder.Stop();
            return;
        }
        stepAside(); // or the open notch would be in the video
        recorder.Start();
    }

    void Go(string what, string words)
    {
        stepAside();
        try { Process.Start(what, words); }
        catch (Exception problem) { Program.Log("record open " + problem.Message); }
    }

    public override void Draw(NotchPen pen)
    {
        DrawFinder(pen);
        if (recorder.Running)
        {
            pen.Write("Recording", pen.Strong, pen.Accent, 256, 60, 280, 22);
            pen.Write(Length(DateTime.Now - recorder.Since), pen.Huge, NotchPen.White, 250, 78, 286, 72);
            return;
        }
        string first = recorder.Busy ? "One moment" : "Record the screen";
        pen.Write(first, pen.Large, NotchPen.White, 256, 58, 280, 28);
        var second = new RectangleF(256, 88, 280, 42);
        string what = "The whole main screen, with what the laptop is playing";
        pen.Write(what, pen.Text, NotchPen.Quiet, second, NotchPen.Paragraph);
        if (!HasLast) return;
        pen.Fill(Last, 9, pen.IsOver(Last) ? NotchPen.Soft : NotchPen.Faint);
        pen.Write("\uE714", pen.Glyph, pen.Accent, new RectangleF(262, 141, 30, 36), NotchPen.Middle);
        pen.Write(Path.GetFileNameWithoutExtension(recorder.LastFile), pen.Small, NotchPen.White, 296, 141, 186, 36);
        pen.Fill(Folder, 9, pen.IsOver(Folder) ? NotchPen.Soft : NotchPen.Faint);
        pen.Write("\uE838", pen.Glyph, NotchPen.White, Folder, NotchPen.Middle);
    }

    // The screen as a camera sees it, with the button in the middle.
    void DrawFinder(NotchPen pen)
    {
        if (pen.Desktop != null) pen.Picture(pen.Desktop, Finder, 8);
        else pen.Fill(Finder, 8, NotchPen.Soft);
        var frame = RectangleF.Inflate(Finder, -10, -10);
        foreach (float x in new[] { frame.X, frame.Right })
            foreach (float y in new[] { frame.Y, frame.Bottom }) DrawCorner(pen, x, y, x == frame.X, y == frame.Y);
        pen.Fill(Round, 28, pen.IsOver(Round) ? NotchPen.White : Color.FromArgb(225, 255, 255, 255));
        var mark = RectangleF.Inflate(Round, recorder.Busy ? -18 : -7, recorder.Busy ? -18 : -7);
        pen.Fill(mark, recorder.Busy ? 5 : 21, Color.FromArgb(232, 66, 58));
    }

    static void DrawCorner(NotchPen pen, float x, float y, bool left, bool top)
    {
        const float Long = 16, Thick = 2;
        pen.Fill(new RectangleF(left ? x : x - Long, top ? y : y - Thick, Long, Thick), 0, NotchPen.White);
        pen.Fill(new RectangleF(left ? x : x - Thick, top ? y : y - Long, Thick, Long), 0, NotchPen.White);
    }
}
