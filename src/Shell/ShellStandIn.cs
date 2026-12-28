// Runs the tray icons and the Windows key on a thread of their own. Other programs wait for an answer
// when they change an icon, so Desk being busy must never hold them up.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

class ShellStandIn : IDisposable
{
    readonly ManualResetEvent started = new ManualResetEvent(false);
    Control inside;
    TrayIcons icons;

    public ShellStandIn(Action<string> keyPressed)
    {
        var thread = new Thread((ThreadStart)delegate { Run(keyPressed); }) { IsBackground = true, Name = "tray and Windows key" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        started.WaitOne(3000);
    }

    void Run(Action<string> keyPressed)
    {
        try
        {
            using (inside = new Control())
            using (icons = new TrayIcons())
            using (new WindowsKey(keyPressed))
            using (var beat = new Timer { Interval = 1000 })
            {
                inside.CreateControl();
                var handle = inside.Handle; // makes BeginInvoke usable
                beat.Tick += delegate { icons.StayFirst(); };
                beat.Start();
                started.Set();
                Application.Run();
            }
        }
        catch (Exception problem) { Program.Log("tray icons " + problem); }
        finally
        {
            icons = null;
            started.Set();
        }
    }

    public List<Dictionary<string, object>> List()
    {
        var now = icons;
        return now == null ? new List<Dictionary<string, object>>() : now.List();
    }

    public void Click(string key, string button, Point at)
    {
        var now = icons;
        if (now != null) now.Click(key, button, at);
    }

    public void Dispose()
    {
        try { inside.Invoke((Action)Application.ExitThread); }
        catch (InvalidOperationException) { } // it had already ended
    }
}
