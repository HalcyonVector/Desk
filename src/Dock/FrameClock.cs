// Calls back once for each picture the screen shows, only while something is moving.
// Windows' ordinary timers are too coarse for this: they skip and repeat pictures.
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

class FrameClock : IDisposable
{
    const float LongestStep = .034f; // after a pause, movement goes on from where it was

    readonly Control owner;
    readonly Action<float> frame; // seconds since the last one
    readonly ManualResetEvent running = new ManualResetEvent(false);
    readonly AutoResetEvent drawn = new AutoResetEvent(false);
    readonly Stopwatch watch = new Stopwatch();
    volatile bool ended;

    public FrameClock(Control owner, Action<float> frame)
    {
        this.owner = owner;
        this.frame = frame;
        new Thread(Run) { IsBackground = true, Name = "dock frames" }.Start();
    }

    public void Start()
    {
        if (running.WaitOne(0)) return;
        watch.Restart();
        running.Set();
    }

    public void Stop() { running.Reset(); }

    void Run()
    {
        while (true)
        {
            running.WaitOne();
            if (ended) return;
            if (DwmFlush() != 0) Thread.Sleep(15);
            try { owner.BeginInvoke((Action)Tick); }
            catch (InvalidOperationException) { return; } // the dock has closed
            drawn.WaitOne(200); // never more than one waiting
        }
    }

    void Tick()
    {
        try
        {
            if (ended || !running.WaitOne(0)) return;
            float seconds = (float)watch.Elapsed.TotalSeconds;
            watch.Restart();
            frame(Math.Min(seconds, LongestStep));
        }
        finally { drawn.Set(); }
    }

    public void Dispose()
    {
        ended = true;
        running.Set();
    }

    [DllImport("dwmapi.dll")] static extern int DwmFlush();
}
