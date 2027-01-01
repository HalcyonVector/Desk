// A thread of its own for things that Windows calls back, such as hooks and windows, so nothing else can hold them up.
using System;
using System.Threading;
using System.Windows.Forms;

class MessageThread : IDisposable
{
    readonly ManualResetEvent started = new ManualResetEvent(false);
    Control inside;

    // make: runs on the new thread. What it gives back is disposed there too, when the thread ends.
    public MessageThread(string name, ThreadPriority priority, Func<IDisposable> make)
    {
        var thread = new Thread((ThreadStart)delegate { Run(name, make); }) { IsBackground = true, Name = name, Priority = priority };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        started.WaitOne(3000);
    }

    void Run(string name, Func<IDisposable> make)
    {
        try
        {
            using (inside = new Control())
            {
                inside.CreateControl();
                var handle = inside.Handle; // makes Invoke usable
                using (make())
                {
                    started.Set();
                    Application.Run();
                }
            }
        }
        catch (Exception problem) { Program.Log(name + " " + problem); }
        finally { started.Set(); }
    }

    public void Dispose()
    {
        try { inside.Invoke((Action)Application.ExitThread); }
        catch (InvalidOperationException) { } // it had already ended
    }
}
