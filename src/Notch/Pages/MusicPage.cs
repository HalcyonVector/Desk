// What is playing, lit by its cover, with its buttons, the volume and the words.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;

class MusicPage : NotchPage
{
    const float Column = 222, ColumnWidth = 314, Bottom = 216;
    static readonly RectangleF Line = new RectangleF(Column, 132, ColumnWidth, 5);
    static readonly RectangleF Speaker = new RectangleF(400, 163, 30, 30), Loud = new RectangleF(438, 176, 98, 5);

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
    public override float Height { get { return Singing ? 306 : Bottom; } }
    public override Color Accent { get { return news.Track == null ? NotchPen.Mint : news.Track.Colour; } }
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

    // Players without a next or previous track leave no gap for it.
    float ToggleLeft(NotchTrack track) { return Column + (track.HasPrevious ? 42 : 0); }
    RectangleF Back { get { return new RectangleF(Column - 4, 160, 36, 36); } }
    RectangleF Toggle(NotchTrack track) { return new RectangleF(ToggleLeft(track), 156, 44, 44); }
    RectangleF Forward(NotchTrack track) { return new RectangleF(ToggleLeft(track) + 50, 160, 36, 36); }

    RectangleF Words(NotchTrack track)
    {
        return new RectangleF(ToggleLeft(track) + (track.HasNext ? 90 : 52), 160, 36, 36);
    }

    public override void AddButtons(List<NotchButton> all)
    {
        var track = news.Track;
        if (track != null)
        {
            if (track.HasPrevious) Add(all, Back, delegate { Press("prev"); });
            Add(all, Toggle(track), delegate { Press("toggle"); });
            if (track.HasNext) Add(all, Forward(track), delegate { Press("next"); });
            if (track.CanSeek && track.Length > 0) AddSlider(all, Line, Done(track), Seek);
            if (Lyrics.IsSong(track)) Add(all, Words(track), lyrics.Switch);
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
        DrawVolume(pen);
        if (track == null || track.Cover == null)
            pen.Write("\uE8D6", pen.HugeGlyph, NotchPen.Faded, new RectangleF(24, 60, 168, 132), NotchPen.Middle);
        if (track == null)
        {
            pen.Write("Nothing is playing", pen.Large, NotchPen.White, Column, 72, ColumnWidth, 28);
            pen.Write("Music and videos from any app show here", pen.Text, NotchPen.Quiet, Column, 100, ColumnWidth, 20);
            return;
        }
        bool artist = track.Artist.Length > 0;
        var title = new RectangleF(Column, 50, ColumnWidth, artist ? 52 : 74);
        pen.Write(track.Title, pen.Large, NotchPen.White, title, artist ? NotchPen.LastLines : NotchPen.Paragraph);
        pen.Write(track.Artist, pen.Text, NotchPen.Quiet, Column, 102, ColumnWidth, 20);
        if (track.Length > 0) DrawLine(pen, track);
        DrawButtons(pen, track);
        if (Singing) DrawWords(pen, track);
    }

    static void DrawLine(NotchPen pen, NotchTrack track)
    {
        pen.Slider(Line, Done(track), pen.Accent, OverSlider(pen, Line));
        string at = Length(TimeSpan.FromSeconds(track.Position));
        string whole = Length(TimeSpan.FromSeconds(track.Length));
        pen.Write(at, pen.Small, NotchPen.Quiet, Column, 138, 80, 18);
        pen.Write(whole, pen.Small, NotchPen.Quiet, new RectangleF(456, 138, 80, 18), NotchPen.Right);
    }

    void DrawButtons(NotchPen pen, NotchTrack track)
    {
        var toggle = Toggle(track);
        if (track.HasPrevious) pen.IconButton(Back, "\uF8AC", pen.Glyph, NotchPen.White);
        pen.Fill(toggle, 22, pen.IsOver(toggle) ? NotchPen.White : pen.Accent);
        pen.Write(track.Playing ? "\uF8AE" : "\uF5B0", pen.Glyph, NotchPen.Dark, toggle, NotchPen.Middle);
        if (track.HasNext) pen.IconButton(Forward(track), "\uF8AD", pen.Glyph, NotchPen.White);
        if (!Lyrics.IsSong(track)) return;
        pen.IconButton(Words(track), "\uE8BD", pen.Glyph, lyrics.On ? pen.Accent : NotchPen.Quiet);
    }

    void DrawWords(NotchPen pen, NotchTrack track)
    {
        var middle = new RectangleF(Side, 234, Width - 2 * Side, 32);
        if (!lyrics.Any)
        {
            string why = lyrics.Looking ? "Looking for the words" : "No timed words for this song";
            pen.Write(why, pen.Text, NotchPen.Quiet, middle, NotchPen.Middle);
            return;
        }
        int now = lyrics.LineAt(track.Position);
        pen.Write(lyrics[now - 1], pen.Text, NotchPen.Faded, new RectangleF(Side, 212, 512, 22), NotchPen.Middle);
        pen.Write(lyrics[now], pen.Large, NotchPen.White, middle, NotchPen.Middle);
        pen.Write(lyrics[now + 1], pen.Text, NotchPen.Quiet, new RectangleF(Side, 266, 512, 22), NotchPen.Middle);
    }

    void DrawVolume(NotchPen pen)
    {
        var volume = sound.Everything;
        if (volume == null) return;
        var ink = volume.Muted ? NotchPen.Red : NotchPen.White;
        pen.IconButton(Speaker, MixerPage.SpeakerGlyph(volume), pen.Glyph, ink);
        pen.Slider(Loud, volume.Level, volume.Muted ? NotchPen.Quiet : NotchPen.White, OverSlider(pen, Loud));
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
