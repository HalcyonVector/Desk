// The sound levels the notch shows. They are read and set away from the drawing, which must never wait for them.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

class NotchSound : IDisposable
{
    static readonly TimeSpan Settling = TimeSpan.FromMilliseconds(900);

    public List<SoundLevel> Levels = new List<SoundLevel>();
    public List<Dictionary<string, object>> Outputs = new List<Dictionary<string, object>>();
    public Action Changed = delegate { };
    readonly Dictionary<string, Bitmap> icons = new Dictionary<string, Bitmap>();
    readonly Dictionary<string, Action> waiting = new Dictionary<string, Action>(); // the newest change for each sound
    bool reading, setting, gone;
    DateTime touched = DateTime.MinValue;

    public SoundLevel Everything { get { return Levels.Find(one => one.Key == AppSounds.Everything); } }
    public SoundLevel Microphone { get { return Levels.Find(one => one.Key == AppSounds.Microphone); } }

    // Apps that are playing come first, so they are never the ones left out.
    public List<SoundLevel> Apps(int most)
    {
        return Levels.Where(one => one.Key != AppSounds.Everything && one.Key != AppSounds.Microphone)
            .OrderByDescending(one => one.Playing).ThenBy(one => one.Key == AppSounds.Windows).ThenBy(one => one.Name)
            .Take(most).ToList();
    }

    public async void Read()
    {
        if (reading || setting || DateTime.Now - touched < Settling) return;
        reading = true;
        try
        {
            var started = DateTime.Now;
            var levels = await Task.Run(() => AppSounds.Read());
            var outputs = await Task.Run(() => Sound.Outputs());
            if (gone || touched > started) return; // moved meanwhile: what was read is old
            bool same = Summary(levels, outputs) == Summary(Levels, Outputs);
            Levels = levels;
            Outputs = outputs;
            if (!same) Changed();
            foreach (var app in Apps(20)) FindIcon(app.Key);
        }
        catch (Exception problem) { Program.Log("notch sound " + problem.Message); }
        finally { reading = false; }
    }

    static string Summary(List<SoundLevel> levels, List<Dictionary<string, object>> outputs)
    {
        var parts = levels.Select(one => one.Key + one.Level.ToString("0.00") + one.Muted + one.Playing);
        return string.Join("|", parts) + string.Join("|", outputs.Select(one => (string)one["id"] + one["on"]));
    }

    public void SetLevel(SoundLevel one, float level)
    {
        one.Level = level;
        if (level > 0) one.Muted = false;
        string key = one.Key;
        Set(key, delegate { AppSounds.SetLevel(key, level); });
    }

    public void Mute(SoundLevel one)
    {
        bool on = one.Muted = !one.Muted;
        string key = one.Key;
        Set(key + " mute", delegate { AppSounds.Mute(key, on); });
    }

    public void PlayThrough(string id)
    {
        foreach (var output in Outputs) output["on"] = (string)output["id"] == id;
        Set("output", delegate { Sound.PlayThrough(id); });
    }

    // Moving a slider asks for more changes than Windows needs, so only the newest one is made.
    async void Set(string what, Action change)
    {
        touched = DateTime.Now;
        waiting[what] = change;
        Changed();
        if (setting) return;
        setting = true;
        try
        {
            while (waiting.Count > 0)
            {
                var next = waiting.First();
                waiting.Remove(next.Key);
                await Task.Run(next.Value);
            }
        }
        catch (Exception problem) { Program.Log("notch sound " + problem.Message); }
        finally { setting = false; }
    }

    public Bitmap IconOf(string app)
    {
        Bitmap ready;
        return icons.TryGetValue(app, out ready) ? ready : null;
    }

    async void FindIcon(string app)
    {
        if (app == AppSounds.Windows || icons.ContainsKey(app)) return;
        icons[app] = null;
        try
        {
            var png = await DeskForm.Sta(delegate { return global::Apps.IconFrom(app, 48); });
            if (png == null || gone) return;
            using (var stream = new MemoryStream(png))
            using (var whole = Image.FromStream(stream)) icons[app] = new Bitmap(whole);
            Changed();
        }
        catch (Exception problem) { Program.Log("notch sound icon " + problem.Message); }
    }

    public void Dispose()
    {
        gone = true;
        foreach (var icon in icons.Values) if (icon != null) icon.Dispose();
        icons.Clear();
    }
}
