// Decides when each reminder is shown. The page sends the coming week's list; this keeps the time.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

class Reminders : IDisposable
{
    class Item { public long At, Start, Until; public string Title, Note, Say; public bool AllDay; public string Key { get { return Start + "|" + Title.Trim().ToLowerInvariant(); } } }

    static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    static long Now { get { return (long)(DateTime.UtcNow - Epoch).TotalMilliseconds; } }

    readonly Timer clock = new Timer { Interval = 5000 };
    readonly string shownFile = Path.Combine(Program.Data, "reminded.txt"); // so a restart never repeats one
    readonly HashSet<string> shown = new HashSet<string>();
    readonly Action<string, string> show;
    List<Item> list = new List<Item>();

    public Reminders(Action<string, string> show)
    {
        this.show = show;
        try { if (File.Exists(shownFile)) foreach (var line in File.ReadAllLines(shownFile)) shown.Add(line); } catch (IOException) { }
        clock.Tick += delegate { Check(); };
        clock.Start();
    }

    public void Set(object value)
    {
        var items = value as System.Collections.IEnumerable;
        if (items == null || value is string) return;
        list = items.OfType<Dictionary<string, object>>().Select(d => new Item
        {
            At = Convert.ToInt64(d["at"]), Start = Convert.ToInt64(d["start"]), Until = Convert.ToInt64(d["until"]),
            Title = Convert.ToString(d["title"]), Note = Convert.ToString(d["note"]), Say = d.ContainsKey("say") ? Convert.ToString(d["say"]) : null, AllDay = Convert.ToBoolean(d["allDay"])
        }).ToList();
        Check();
    }

    void Check()
    {
        if (list.Count == 0 || ReminderCard.MustWait) return;
        long now = Now;
        var due = list.Where(i => i.At <= now && now < i.Until && !shown.Contains(i.Key)).OrderBy(i => i.Start).ToList();
        if (due.Count == 0) return;
        foreach (var i in due) shown.Add(i.Key);
        shown.RemoveWhere(k => { long t; return !long.TryParse(k.Split('|')[0], out t) || t < now - 3 * 86400000L; });
        try { File.WriteAllLines(shownFile, shown); } catch (IOException) { }
        if (due.Count == 1) show(Heading(due[0], now), due[0].Note);
        else show(due.Count + " reminders", string.Join("\n", due.Take(4).Select(i => Heading(i, now))) + (due.Count > 4 ? "\nand " + (due.Count - 4) + " more" : ""));
    }

    static string Heading(Item i, long now)
    {
        if (i.Say != null) return i.Say;
        if (i.AllDay) return "Today: " + i.Title;
        long min = (i.Start - now + 30000) / 60000;
        return i.Title + (min < 1 ? now < i.Start + 60000 ? " starts now" : " has started" : min < 60 ? " in " + min + " min" : min % 60 == 0 ? " in " + min / 60 + " h" : " in " + min / 60 + " h " + min % 60 + " min");
    }

    public void Dispose() { clock.Dispose(); }
}
