// What is playing, with its cover, its buttons and the volume.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;

class MusicPage : NotchPage
{
    static readonly RectangleF Picture = new RectangleF(24, 58, 116, 116);
    static readonly RectangleF Line = new RectangleF(160, 113, 376, 4);
    static readonly RectangleF Back = new RectangleF(156, 138, 36, 36), Toggle = new RectangleF(198, 136, 40, 40);
    static readonly RectangleF Forward = new RectangleF(244, 138, 36, 36);
    static readonly RectangleF Words = new RectangleF(290, 138, 36, 36);
    static readonly RectangleF Speaker = new RectangleF(348, 141, 30, 30), Loud = new RectangleF(388, 154, 148, 4);

    readonly NotchNews news;
    readonly NotchSound sound;
    readonly Lyrics lyrics;
    public DateTime Touched = DateTime.MinValue; // a player gets a moment before it is asked again

    public MusicPage(NotchNews news, NotchSound sound, Lyrics lyrics)
    {
        this.lyrics = lyrics;
        this.news = news;
        this.sound = sound;
    }

    public override string Title { get { return "Music"; } }
    public override string Glyph { get { return "\uE8D6"; } }
    public override float Height { get { return Singing ? 288 : 194; } }
    bool Singing { get { return lyrics.On && Lyrics.IsSong(news.Track); } }

    public override void Opened()
    {
        sound.Read();
        lyrics.Find(news.Track);
    }

    public override void EachSecond() { Opened(); }

    public override string Moving()
    {
        var track = news.Track;
        if (track == null || !track.Playing) return "";
        return Math.Floor(track.Position) + (Singing ? " " + lyrics.LineAt(track.Position) : "");
    }

    public override void AddButtons(List<NotchButton> all)
    {
        var track = news.Track;
        if (track != null)
        {
            if (track.HasPrevious) Add(all, Back, delegate { Press("prev"); });
            Add(all, Toggle, delegate { Press("toggle"); });
            if (track.HasNext) Add(all, Forward, delegate { Press("next"); });
            if (track.CanSeek && track.Length > 0) AddSlider(all, Line, Done(track), Seek);
            if (Lyrics.IsSong(track)) Add(all, Words, lyrics.Switch);
        }
        var volume = sound.Everything;
        if (volume == null) return;
        Add(all, Speaker, delegate { sound.Mute(volume); });
        AddSlider(all, Loud, volume.Level, delegate(float level) { sound.SetLevel(volume, level); });
    }

    static float Done(NotchTrack track) { return (float)(track.Position / Math.Max(1, track.Length)); }

    public override void Draw(NotchPen pen)
    {
        var track = news.Track;
        pen.Cover(track, Picture, 16);
        DrawVolume(pen);
        if (track == null)
        {
            pen.Write("Nothing is playing", pen.Large, NotchPen.White, 160, 62, 376, 28);
            pen.Write("Music and videos from any app show here", pen.Text, NotchPen.Quiet, 160, 90, 376, 20);
            return;
        }
        pen.Write(track.Title, pen.Large, NotchPen.White, 160, 56, 376, 28);
        pen.Write(track.Artist, pen.Text, NotchPen.Quiet, 160, 82, 376, 20);
        if (track.Length > 0)
        {
            pen.Slider(Line, Done(track), NotchPen.White, OverSlider(pen, Line));
            string at = Length(TimeSpan.FromSeconds(track.Position));
            string whole = Length(TimeSpan.FromSeconds(track.Length));
            pen.Write(at, pen.Small, NotchPen.Quiet, 160, 119, 80, 18);
            pen.Write(whole, pen.Small, NotchPen.Quiet, new RectangleF(456, 119, 80, 18), NotchPen.Right);
        }
        if (track.HasPrevious) pen.IconButton(Back, "\uF8AC", pen.Glyph, NotchPen.White);
        pen.Fill(Toggle, 20, pen.IsOver(Toggle) ? NotchPen.Mint : NotchPen.White);
        pen.Write(track.Playing ? "\uF8AE" : "\uF5B0", pen.Glyph, NotchPen.Dark, Toggle, NotchPen.Middle);
        if (track.HasNext) pen.IconButton(Forward, "\uF8AD", pen.Glyph, NotchPen.White);
        if (!Lyrics.IsSong(track)) return;
        pen.IconButton(Words, "\uE8BD", pen.Glyph, lyrics.On ? NotchPen.Mint : NotchPen.Quiet);
        if (lyrics.On) DrawWords(pen, track);
    }

    void DrawWords(NotchPen pen, NotchTrack track)
    {
        pen.Fill(new RectangleF(Side, 188, Width - 2 * Side, 1), 0, NotchPen.Soft);
        var middle = new RectangleF(Side, 218, Width - 2 * Side, 28);
        if (!lyrics.Any)
        {
            string why = lyrics.Looking ? "Looking for the words" : "No timed words for this song";
            pen.Write(why, pen.Text, NotchPen.Quiet, middle, NotchPen.Middle);
            return;
        }
        int now = lyrics.LineAt(track.Position);
        pen.Write(lyrics[now - 1], pen.Text, NotchPen.Quiet, new RectangleF(Side, 196, 512, 22), NotchPen.Middle);
        pen.Write(lyrics[now], pen.Large, NotchPen.Mint, middle, NotchPen.Middle);
        pen.Write(lyrics[now + 1], pen.Text, NotchPen.Quiet, new RectangleF(Side, 246, 512, 22), NotchPen.Middle);
    }

    void DrawVolume(NotchPen pen)
    {
        var volume = sound.Everything;
        if (volume == null) return;
        var ink = volume.Muted ? NotchPen.Red : NotchPen.White;
        pen.IconButton(Speaker, MixerPage.SpeakerGlyph(volume), pen.Glyph, ink);
        var color = volume.Muted ? NotchPen.Quiet : NotchPen.Mint;
        pen.Slider(Loud, volume.Level, color, OverSlider(pen, Loud));
    }

    void Seek(float share)
    {
        var track = news.Track;
        if (track == null) return;
        track.At = share * track.Length;
        track.ReadAt = DateTime.Now;
        Send(track, "seek " + track.At.ToString("0.0", CultureInfo.InvariantCulture));
    }

    void Press(string key)
    {
        var track = news.Track;
        if (track == null) return;
        if (key == "toggle") // shown at once: some players take a moment to say so
        {
            track.At = track.Position;
            track.ReadAt = DateTime.Now;
            track.Playing = !track.Playing;
        }
        Send(track, key);
    }

    async void Send(NotchTrack track, string key)
    {
        Touched = DateTime.Now;
        Changed();
        try { await Media.Press(track.App, key); }
        catch (Exception problem) { Program.Log("notch press " + problem.Message); }
    }
}
