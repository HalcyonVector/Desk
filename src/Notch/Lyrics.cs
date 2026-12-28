// The words of the song that is playing, with the time of each line, from lrclib.net. Off until it is turned on,
// because it tells that service the names of the song and the artist.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

class LyricLine
{
    public double At;
    public string Text;
}

class Lyrics
{
    const string Service = "https://lrclib.net/api/";
    const double LongestSong = 900, Ahead = .25; // seconds: a line is shown just before it is sung, not just after
    static readonly string SavedFile = Path.Combine(Program.Data, "lyrics.txt");
    static readonly Regex Timed = new Regex(@"^\[(\d+):(\d+(?:\.\d+)?)\]\s*(.*)$");

    public Action Changed = delegate { };
    public bool On { get; private set; }
    public bool Looking { get; private set; }
    List<LyricLine> lines = new List<LyricLine>();
    string asked = "";

    public Lyrics() { On = File.Exists(SavedFile) && File.ReadAllText(SavedFile).Trim() == "on"; }

    public void Switch()
    {
        On = !On;
        asked = "";
        lines = new List<LyricLine>();
        File.WriteAllText(SavedFile, On ? "on" : "off");
        Changed();
    }

    // Videos have no artist, and their titles are nobody else's business.
    public static bool IsSong(NotchTrack track)
    {
        return track != null && track.Artist.Length > 0 && track.Title.Length > 0 && track.Length < LongestSong;
    }

    public async void Find(NotchTrack track)
    {
        if (!On || !IsSong(track) || asked == track.Key) return;
        string key = asked = track.Key, artist = track.Artist, title = track.Title;
        double length = track.Length;
        lines = new List<LyricLine>();
        Looking = true;
        Changed();
        var found = new List<LyricLine>();
        try { found = await Task.Run(() => Ask(artist, title, length)); }
        catch (Exception problem) { Program.Log("lyrics " + problem.GetType().Name); } // never which song
        if (asked != key) return; // another song has started
        lines = found;
        Looking = false;
        Changed();
    }

    static List<LyricLine> Ask(string artist, string title, double length)
    {
        string words = "track_name=" + Uri.EscapeDataString(title) + "&artist_name=" + Uri.EscapeDataString(artist);
        var answer = Outside.Get(Service + "search?" + words);
        if (answer.Code != 200) return new List<LyricLine>();
        var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        var all = json.DeserializeObject(Encoding.UTF8.GetString(answer.Body)) as IEnumerable;
        if (all == null) return new List<LyricLine>();
        // Another recording of the same song has its lines at other times.
        var best = all.OfType<Dictionary<string, object>>()
            .Where(song => song.ContainsKey("syncedLyrics") && song["syncedLyrics"] is string)
            .Select(song => new { Words = (string)song["syncedLyrics"], Off = Off(song, length) })
            .Where(song => song.Off < 4).OrderBy(song => song.Off).FirstOrDefault();
        return best == null ? new List<LyricLine>() : Read(best.Words);
    }

    static double Off(Dictionary<string, object> song, double length)
    {
        object said;
        if (length <= 0 || !song.TryGetValue("duration", out said) || said == null) return 0;
        return Math.Abs(Convert.ToDouble(said, CultureInfo.InvariantCulture) - length);
    }

    public static List<LyricLine> Read(string words)
    {
        var found = new List<LyricLine>();
        foreach (string line in words.Split('\n'))
        {
            var match = Timed.Match(line.Trim());
            if (!match.Success) continue;
            double seconds = double.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
            found.Add(new LyricLine { At = int.Parse(match.Groups[1].Value) * 60 + seconds, Text = match.Groups[3].Value });
        }
        return found.OrderBy(line => line.At).ToList();
    }

    public bool Any { get { return lines.Count > 0; } }

    // The line being sung, or -1 before the first.
    public int LineAt(double position) { return lines.FindLastIndex(line => line.At <= position + Ahead); }

    public string this[int index]
    {
        get
        {
            if (index < 0 || index >= lines.Count) return "";
            return lines[index].Text.Length > 0 ? lines[index].Text : "\u266A"; // a part without words
        }
    }
}
