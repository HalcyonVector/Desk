// Recording the screen, and the last video that was made.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;

class RecordPage : NotchPage
{
    static readonly RectangleF Round = new RectangleF(24, 64, 72, 72);
    static readonly RectangleF Last = new RectangleF(24, 156, 400, 40), Folder = new RectangleF(434, 156, 102, 40);

    readonly RecorderLink recorder;
    readonly Action stepAside;

    public RecordPage(RecorderLink recorder, Action stepAside)
    {
        this.recorder = recorder;
        this.stepAside = stepAside;
    }

    public override string Title { get { return "Record"; } }
    public override string Glyph { get { return "\uE7C8"; } }
    public override float Height { get { return HasLast ? 214 : 156; } }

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
        pen.Fill(Round, 36, pen.IsOver(Round) ? NotchPen.Soft : NotchPen.Faint);
        var mark = recorder.Busy ? RectangleF.Inflate(Round, -24, -24) : RectangleF.Inflate(Round, -18, -18);
        pen.Fill(mark, recorder.Busy ? 6 : 18, NotchPen.Red);
        string first = "Record the screen", second = "The whole main screen, with what the laptop is playing";
        if (recorder.Running)
        {
            first = Length(DateTime.Now - recorder.Since);
            second = "Recording. Click to stop";
        }
        else if (recorder.Busy) first = "One moment";
        pen.Write(first, pen.Large, NotchPen.White, 116, 70, 420, 28);
        pen.Write(second, pen.Text, NotchPen.Quiet, 116, 98, 420, 20);
        if (!HasLast) return;
        pen.Fill(Last, 11, pen.IsOver(Last) ? NotchPen.Soft : NotchPen.Faint);
        pen.Write("\uE714", pen.Glyph, NotchPen.White, new RectangleF(32, 156, 32, 40), NotchPen.Middle);
        pen.Write(Path.GetFileName(recorder.LastFile), pen.Text, NotchPen.White, 70, 156, 344, 40);
        pen.Chip(Folder, "Show folder", false);
    }
}
