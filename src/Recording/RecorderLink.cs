// Starts and stops the recorder, which is a program of its own, and says when a video is ready.
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

class RecorderLink : IDisposable
{
    public Action Changed = delegate { };
    public Action<string> Saved = delegate { }; // the file, or null when it went wrong
    public DateTime Since; // when the first picture was taken
    public string LastFile;
    readonly Control owner;
    EventWaitHandle stop, ready;
    Process recorder;

    public RecorderLink(Control owner) { this.owner = owner; }

    public bool Busy { get { return recorder != null; } }
    public bool Running { get { return recorder != null && Since != DateTime.MinValue; } }

    static string Folder
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Desk"); }
    }

    public void Start()
    {
        if (Busy) return;
        Directory.CreateDirectory(Folder);
        string file = Path.Combine(Folder, "Screen " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss") + ".mp4");
        string name = "Desk.recording." + Guid.NewGuid().ToString("N");
        stop = new EventWaitHandle(false, EventResetMode.ManualReset, name);
        ready = new EventWaitHandle(false, EventResetMode.ManualReset, name + ".ready");
        Since = DateTime.MinValue;
        int self = Process.GetCurrentProcess().Id;
        string words = string.Format("--data \"{0}\" --record \"{1}\" {2} {3}", Program.Data, file, name, self);
        var how = new ProcessStartInfo(Application.ExecutablePath, words);
        recorder = new Process { StartInfo = how, EnableRaisingEvents = true };
        recorder.Exited += delegate { Later(delegate { Finish(file); }); };
        ThreadPool.RegisterWaitForSingleObject(ready, delegate(object unused, bool late)
        {
            if (!late) Later(Started);
        }, null, TimeSpan.FromSeconds(20), true);
        recorder.Start();
        Changed();
    }

    void Later(Action work)
    {
        try { owner.BeginInvoke(work); }
        catch (InvalidOperationException) { } // the notch has been closed
    }

    void Started()
    {
        if (!Busy) return;
        Since = DateTime.Now;
        Changed();
    }

    public void Stop() { if (Busy) stop.Set(); }

    void Finish(string file)
    {
        if (!Busy) return;
        bool good = recorder.ExitCode == 0 && File.Exists(file);
        Forget();
        if (good) LastFile = file;
        Saved(good ? file : null);
        Changed();
    }

    void Forget()
    {
        recorder.Dispose();
        recorder = null;
        stop.Dispose();
        ready.Dispose();
        Since = DateTime.MinValue;
    }

    // Closing the notch ends a recording, and the recorder still completes its file.
    public void Dispose()
    {
        if (!Busy) return;
        stop.Set();
        Forget();
    }
}
