// Lets another program on this laptop hand over a to-do, a purchase, a date or a class to mark. It leaves a small
// file in Desk's folder, the page carries it out, and the answer goes into a file beside it. Files left while Desk was closed wait for it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

class Inbox : IDisposable
{
    const int MostAtOnce = 20;
    const int MostBytes = 4096;
    static readonly TimeSpan AskAgain = TimeSpan.FromSeconds(10);
    static readonly TimeSpan KeepAnswers = TimeSpan.FromHours(1);
    static readonly Regex Name = new Regex("^[a-z0-9-]{8,40}$");

    readonly string folder = Path.Combine(Program.Data, "inbox");
    readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = MostBytes };
    readonly Timer clock = new Timer { Interval = 500 };
    readonly Dictionary<string, DateTime> handed = new Dictionary<string, DateTime>();
    readonly Action<object> handOver;

    public Inbox(Action<object> handOver)
    {
        this.handOver = handOver;
        clock.Tick += delegate { Look(); };
    }

    // The page says when it can take things, also after it was loaded again.
    public void Open()
    {
        handed.Clear();
        ClearAnswers();
        clock.Start();
    }

    void Look()
    {
        try
        {
            if (!Directory.Exists(folder)) return;
            var waiting = new DirectoryInfo(folder).GetFiles("*.json").OrderBy(f => f.LastWriteTimeUtc);
            var ready = waiting.Where(IsNew).Take(MostAtOnce).Select(Read).Where(one => one != null).ToList();
            if (ready.Count > 0) handOver(ready);
        }
        catch (IOException x) { Program.Log("inbox failed " + x.Message); }
        catch (UnauthorizedAccessException x) { Program.Log("inbox failed " + x.Message); }
    }

    bool IsNew(FileInfo file)
    {
        var id = Path.GetFileNameWithoutExtension(file.Name);
        DateTime last;
        if (!Name.IsMatch(id) || file.Length > MostBytes) return false;
        return !handed.TryGetValue(id, out last) || DateTime.UtcNow - last > AskAgain;
    }

    object Read(FileInfo file)
    {
        var id = Path.GetFileNameWithoutExtension(file.Name);
        handed[id] = DateTime.UtcNow;
        try
        {
            var one = json.Deserialize<Dictionary<string, object>>(File.ReadAllText(file.FullName, Encoding.UTF8));
            if (one == null) return null;
            one["id"] = id;
            return one;
        }
        catch (ArgumentException) { return null; } // not something Desk can read, so it stays where it is
        catch (InvalidOperationException) { return null; }
    }

    // The page has dealt with one. The answer appears in one step, so nobody reads half of it.
    public void Answer(object value)
    {
        var answer = value as Dictionary<string, object>;
        object said;
        if (answer == null || !answer.TryGetValue("id", out said)) return;
        var id = said as string ?? "";
        if (!Name.IsMatch(id)) return;
        var path = Path.Combine(folder, id);
        File.WriteAllText(path + ".part", json.Serialize(answer), new UTF8Encoding(false));
        File.Delete(path + ".answer");
        File.Move(path + ".part", path + ".answer");
        File.Delete(path + ".json");
        handed.Remove(id);
    }

    // Nobody waited for these, because Desk was closed when they were asked.
    void ClearAnswers()
    {
        try
        {
            if (!Directory.Exists(folder)) return;
            var old = new DirectoryInfo(folder).GetFiles("*.answer").Where(f => DateTime.UtcNow - f.LastWriteTimeUtc > KeepAnswers);
            foreach (var file in old) file.Delete();
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public void Dispose() { clock.Dispose(); }
}
