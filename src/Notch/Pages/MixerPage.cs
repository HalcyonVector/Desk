// Where the sound plays, and how loud each app is.
using System;
using System.Collections.Generic;
using System.Drawing;

class MixerPage : NotchPage
{
    const int MostApps = 4, MostOutputs = 3;
    const float StripWidth = 62, StripHeight = 116, Gap = 20;

    readonly NotchSound sound;
    readonly Dictionary<string, Color> colors = new Dictionary<string, Color>();

    public MixerPage(NotchSound sound) { this.sound = sound; }

    public override string Title { get { return "Sound"; } }
    public override string Glyph { get { return "\uE9E9"; } }
    public override float Height { get { return First + 28 + StripHeight + 38; } }
    public override Color Accent { get { return NotchPen.Mint; } }

    public override void Opened() { sound.Read(); }
    public override void EachSecond() { sound.Read(); }

    // Choosing between outputs makes sense only when there is more than one.
    bool Choosing { get { return sound.Outputs.Count > 1; } }
    float First { get { return Choosing ? Top + 44 : Top + 4; } }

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

    // Each sound is a strip that fills up, side by side as on a mixing desk.
    RectangleF StripArea(int index, int count)
    {
        float all = count * StripWidth + (count - 1) * Gap;
        return new RectangleF((Width - all) / 2 + index * (StripWidth + Gap), First + 28, StripWidth, StripHeight);
    }

    static RectangleF MuteArea(RectangleF strip) { return new RectangleF(strip.X + 15, strip.Bottom - 38, 32, 32); }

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
            var strip = StripArea(i, rows.Count);
            Action mute = delegate { sound.Mute(one); };
            if (one == sound.Microphone)
            {
                Add(all, strip, mute);
                continue;
            }
            Action<float> slide = delegate(float level) { sound.SetLevel(one, level); };
            all.Add(new NotchButton { Area = strip, Rail = strip, Now = one.Level, Slide = slide });
            Add(all, MuteArea(strip), mute);
        }
    }

    public override void Draw(NotchPen pen)
    {
        for (int i = 0; Choosing && i < Math.Min(MostOutputs, sound.Outputs.Count); i++)
            pen.Chip(OutputArea(i), (string)sound.Outputs[i]["name"], (bool)sound.Outputs[i]["on"]);
        var rows = Rows();
        for (int i = 0; i < rows.Count; i++) DrawStrip(pen, rows[i], StripArea(i, rows.Count));
    }

    void DrawStrip(NotchPen pen, SoundLevel one, RectangleF strip)
    {
        bool microphone = one == sound.Microphone;
        var icon = sound.IconOf(one.Key);
        var place = new RectangleF(strip.X + 20, strip.Y - 29, 22, 22);
        if (icon != null) pen.Picture(icon, place, 5);
        else pen.Write(GlyphOf(one), pen.Glyph, NotchPen.White, place, NotchPen.Middle);

        float level = one.Muted ? 0 : microphone ? 1 : one.Level;
        pen.Level(strip, 18, level, ColorOf(one, icon));
        if (pen.IsOver(strip)) pen.Outline(strip, 18, NotchPen.White, false);
        string words = one.Muted ? "Muted" : microphone ? "On" : Math.Round(one.Level * 100) + "%";
        var top = new RectangleF(strip.X, strip.Y + 8, strip.Width, 20);
        pen.Write(words, pen.Small, level > .84f ? NotchPen.Dark : NotchPen.White, top, NotchPen.Middle);

        var mute = MuteArea(strip);
        string glyph = !microphone ? SpeakerGlyph(one) : one.Muted ? "\uF781" : "\uE720";
        var ink = one.Muted ? NotchPen.Red : level > .2f ? NotchPen.Dark : NotchPen.White;
        if (!microphone && pen.IsOver(mute)) pen.Fill(mute, 16, Color.FromArgb(70, 255, 255, 255));
        pen.Write(glyph, pen.Glyph, ink, mute, NotchPen.Middle);
        var name = new RectangleF(strip.X - 9, strip.Bottom + 8, strip.Width + 18, 18);
        pen.Write(one.Name, pen.Tiny, NotchPen.White, name, NotchPen.Middle);
    }

    // Apps are filled in the colour of their icon.
    Color ColorOf(SoundLevel one, Bitmap icon)
    {
        if (one.Key == AppSounds.Everything) return NotchPen.White;
        if (icon == null) return NotchPen.Mint;
        Color known;
        if (!colors.TryGetValue(one.Key, out known)) known = colors[one.Key] = NotchLight.ColourOf(icon);
        return known;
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
