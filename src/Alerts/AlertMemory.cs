// Which alerts are switched off, and when the slow ones were last shown, so a restart doesn't repeat them.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

class AlertMemory
{
    public class Saved
    {
        public List<string> Off = new List<string>();
        public Dictionary<string, string> Said = new Dictionary<string, string>();
    }

    readonly string file;
    readonly Saved saved;

    public AlertMemory(string file)
    {
        this.file = file;
        saved = Load(file) ?? new Saved();
        saved.Off = saved.Off ?? new List<string>();
        saved.Said = saved.Said ?? new Dictionary<string, string>();
    }

    static Saved Load(string file)
    {
        try { return File.Exists(file) ? new JavaScriptSerializer().Deserialize<Saved>(File.ReadAllText(file)) : null; }
        catch (Exception problem) // damaged: every alert is on again
        {
            Program.Log("alerts file " + problem.Message);
            return null;
        }
    }

    public string[] Off { get { return saved.Off.ToArray(); } }
    public bool IsOn(string kind) { return !saved.Off.Contains(kind); }

    public void Switch(string kind, bool on)
    {
        saved.Off.Remove(kind);
        if (!on) saved.Off.Add(kind);
        Save();
    }

    // Gives true, and remembers it, unless this was already said within that time.
    public bool IsNews(string what, TimeSpan within, DateTime now)
    {
        string before;
        DateTime when;
        if (saved.Said.TryGetValue(what, out before) && DateTime.TryParse(before, out when) && now - when < within) return false;
        saved.Said[what] = now.ToString("s");
        Save();
        return true;
    }

    public void Forget(string what)
    {
        if (saved.Said.Remove(what)) Save();
    }

    void Save()
    {
        try { File.WriteAllText(file, new JavaScriptSerializer().Serialize(saved)); }
        catch (IOException problem) { Program.Log("alerts file " + problem.Message); }
    }
}
