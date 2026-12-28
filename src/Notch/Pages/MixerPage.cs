// Where the sound plays, and how loud each app is.
using System;
using System.Collections.Generic;
using System.Drawing;

class MixerPage : NotchPage
{
    const int MostApps = 4, MostOutputs = 3;
    const float Row = 40;

    readonly NotchSound sound;

    public MixerPage(NotchSound sound) { this.sound = sound; }

    public override string Title { get { return "Sound"; } }
    public override string Glyph { get { return "\uE9E9"; } }
    public override float Height { get { return FirstRow + Rows().Count * Row + 12; } }

    public override void Opened() { sound.Read(); }
    public override void EachSecond() { sound.Read(); }

    // Choosing between outputs makes sense only when there is more than one.
    bool Choosing { get { return sound.Outputs.Count > 1; } }
    float FirstRow { get { return Choosing ? Top + 40 : Top - 2; } }

    List<SoundLevel> Rows()
    {
        var rows = sound.Apps(MostApps);
        if (sound.Everything != null) rows.Insert(0, sound.Everything);
        if (sound.Microphone != null) rows.Add(sound.Microphone);
        return rows;
    }

    RectangleF OutputArea(int index)
    {
        int count = Math.Min(MostOutputs, sound.Outputs.Count);
        float width = (Width - 2 * Side - 8 * (count - 1)) / count;
        return new RectangleF(Side + index * (width + 8), Top, width, 30);
    }

    RectangleF MuteArea(int row) { return new RectangleF(506, FirstRow + row * Row + 5, 30, 30); }
    RectangleF RailArea(int row) { return new RectangleF(232, FirstRow + row * Row + 18, 214, 4); }

    public override void AddButtons(List<NotchButton> all)
    {
        for (int i = 0; Choosing && i < Math.Min(MostOutputs, sound.Outputs.Count); i++)
        {
            var id = (string)sound.Outputs[i]["id"];
            Add(all, OutputArea(i), delegate { sound.PlayThrough(id); });
        }
        var rows = Rows();
        for (int i = 0; i < rows.Count; i++)
        {
            var one = rows[i];
            Add(all, MuteArea(i), delegate { sound.Mute(one); });
            if (one != sound.Microphone)
                AddSlider(all, RailArea(i), one.Level, delegate(float level) { sound.SetLevel(one, level); });
        }
    }

    public override void Draw(NotchPen pen)
    {
        for (int i = 0; Choosing && i < Math.Min(MostOutputs, sound.Outputs.Count); i++)
            pen.Chip(OutputArea(i), (string)sound.Outputs[i]["name"], (bool)sound.Outputs[i]["on"]);
        var rows = Rows();
        for (int i = 0; i < rows.Count; i++) DrawRow(pen, rows[i], i);
    }

    void DrawRow(NotchPen pen, SoundLevel one, int row)
    {
        float top = FirstRow + row * Row;
        bool microphone = one == sound.Microphone;
        if (row > 0) pen.Fill(new RectangleF(Side, top, Width - 2 * Side, 1), 0, NotchPen.Faint);
        var icon = sound.IconOf(one.Key);
        var place = new RectangleF(Side, top + 9, 22, 22);
        if (icon != null) pen.Picture(icon, place, 5);
        else pen.Write(GlyphOf(one), pen.Glyph, NotchPen.White, place, NotchPen.Middle);
        pen.Write(one.Name, pen.Text, NotchPen.White, 56, top + 8, 164, 24);
        string mute = microphone ? one.Muted ? "\uF781" : "\uE720" : SpeakerGlyph(one);
        pen.IconButton(MuteArea(row), mute, pen.Glyph, one.Muted ? NotchPen.Red : NotchPen.Quiet);
        if (microphone)
        {
            string state = one.Muted ? "Muted, apps can't hear you" : "On";
            pen.Write(state, pen.Text, NotchPen.Quiet, 232, top + 8, 264, 24);
            return;
        }
        var color = one.Muted ? NotchPen.Quiet : row == 0 ? NotchPen.White : NotchPen.Mint;
        pen.Slider(RailArea(row), one.Level, color, OverSlider(pen, RailArea(row)));
        string level = one.Muted ? "Muted" : Math.Round(one.Level * 100) + "%";
        pen.Write(level, pen.Small, NotchPen.Quiet, new RectangleF(450, top + 8, 50, 24), NotchPen.Right);
    }

    static string GlyphOf(SoundLevel one)
    {
        if (one.Key == AppSounds.Everything) return "\uE7F5";
        return one.Key == AppSounds.Microphone ? "\uE720" : one.Key == AppSounds.Windows ? "\uE7F8" : "\uE8D6";
    }

    public static string SpeakerGlyph(SoundLevel one)
    {
        if (one.Muted) return "\uE74F";
        return one.Level < .01f ? "\uE992" : one.Level < .34f ? "\uE993" : one.Level < .67f ? "\uE994" : "\uE995";
    }
}
