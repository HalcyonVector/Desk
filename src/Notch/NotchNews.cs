// What the notch knows: the track, the plan, the timer and any reminder that is waiting.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

class NotchPlan
{
    public string Title, Note;
    public DateTime Start, Until;
    public bool AllDay;
}

class NotchNotice
{
    public string Title, Note;
    public string Glyph = "\uEA8F";
    public Color Colour; // empty: the wallpaper's
    public Action Clicked;
    public Func<bool> Seen = delegate { return false; }; // no longer news, because you are looking at it
    public DateTime Since = DateTime.Now;
    public TimeSpan Shown; // how long you could have read it
}

class NotchTrack
{
    public string Key, App, Title, Artist;
    public bool Playing, CanSeek, HasNext, HasPrevious;
    public double Length, At;
    public DateTime ReadAt;
    public Bitmap Cover;
    public bool IsIcon; // the player shares no cover, so it is the app's icon
    Color colour;

    public Color Colour
    {
        get
        {
            if (Cover == null) return NotchPen.Mint;
            if (colour.IsEmpty) colour = NotchLight.ColourOf(Cover);
            return colour;
        }
    }

    public double Position
    {
        get { return Math.Min(Length, Playing ? At + (DateTime.Now - ReadAt).TotalSeconds : At); }
    }
}

class NotchNews : IDisposable
{
    static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    static readonly string SavedFile = Path.Combine(Program.Data, "notch.json");
    public readonly List<NotchNotice> Notices = new List<NotchNotice>();
    public List<NotchPlan> Plan = new List<NotchPlan>();
    public NotchTrack Track;
    public DateTime TimerEnd;
    public bool TwentyFour;

    public bool TimerRunning { get { return TimerEnd > DateTime.Now; } }

    // The plan from last time, so the notch has something to say before the page has loaded.
    public void Remember()
    {
        try
        {
            if (!File.Exists(SavedFile)) return;
            Read(new JavaScriptSerializer().DeserializeObject(File.ReadAllText(SavedFile)));
        }
        catch (Exception problem) { Program.Log("notch plan " + problem.Message); } // damaged: the page sends it again
    }

    public void TakePlan(object value)
    {
        Read(value);
        try { File.WriteAllText(SavedFile, new JavaScriptSerializer().Serialize(value)); }
        catch (IOException) { }
    }

    void Read(object value)
    {
        var parts = value as Dictionary<string, object>;
        if (parts == null) return;
        TwentyFour = (bool)parts["twentyFour"];
        TimerEnd = parts["timerEnd"] == null ? DateTime.MinValue : Local(parts["timerEnd"]);
        Plan = ((IEnumerable)parts["plan"]).OfType<Dictionary<string, object>>().Select(one => new NotchPlan
        {
            Title = (string)one["title"],
            Note = one["note"] as string ?? "",
            Start = Local(one["start"]),
            Until = Local(one["until"]),
            AllDay = (bool)one["allDay"],
        }).ToList();
    }

    static DateTime Local(object milliseconds) { return Epoch.AddMilliseconds(Convert.ToDouble(milliseconds)).ToLocalTime(); }

    // Gives true when another track has started.
    public async Task<bool> ReadTrack()
    {
        var now = await Media.Now(Track == null ? null : Track.Key) as Dictionary<string, object>;
        if (now == null)
        {
            Forget();
            return false;
        }
        var next = new NotchTrack
        {
            Key = (string)now["key"], App = (string)now["app"],
            Title = (string)now["title"], Artist = now["artist"] as string ?? "",
            Playing = (bool)now["playing"], CanSeek = (bool)now["seek"],
            HasNext = (bool)now["next"], HasPrevious = (bool)now["prev"],
            Length = Convert.ToDouble(now["length"]), At = Convert.ToDouble(now["at"]), ReadAt = DateTime.Now,
        };
        bool same = Track != null && Track.Key == next.Key;
        if (same)
        {
            next.Cover = Track.Cover;
            next.IsIcon = Track.IsIcon;
        }
        else
        {
            Forget();
            next.Cover = FromPage(now["art"] as string);
        }
        Track = next;
        return !same;
    }

    // Players that share no cover, such as the Netflix app, get the app's own icon.
    public async Task<bool> FindIcon()
    {
        var track = Track;
        if (track == null || track.Cover != null || !Apps.Valid(track.App)) return false;
        var png = await DeskForm.Sta(delegate { return Apps.Icon(track.App, 256); });
        if (png == null || track != Track && (Track == null || Track.Key != track.Key)) return false;
        Track.Cover = Picture(png);
        Track.IsIcon = true;
        return true;
    }

    static Bitmap FromPage(string data)
    {
        return data == null ? null : Picture(Convert.FromBase64String(data.Substring(data.IndexOf(',') + 1)));
    }

    static Bitmap Picture(byte[] bytes)
    {
        using (var stream = new MemoryStream(bytes))
        using (var whole = Image.FromStream(stream)) return new Bitmap(whole, 320, 320);
    }

    void Forget()
    {
        if (Track != null && Track.Cover != null) Track.Cover.Dispose();
        Track = null;
    }

    public void Dispose() { Forget(); }
}
