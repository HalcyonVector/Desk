// A Discord call: how long it has lasted, muting, and how loud the others are.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

class DiscordPage : NotchPage
{
    static readonly RectangleF Me = new RectangleF(290, 66, 56, 56), Them = new RectangleF(376, 66, 56, 56);
    static readonly RectangleF App = new RectangleF(462, 66, 56, 56), Loud = new RectangleF(92, 183, 380, 5);

    readonly DiscordCall call;
    readonly NotchSound sound;
    readonly Action open;

    public DiscordPage(DiscordCall call, NotchSound sound, Action open)
    {
        this.call = call;
        this.sound = sound;
        this.open = open;
    }

    public override string Title { get { return "Discord"; } }
    public override string Glyph { get { return "\uE95B"; } }
    public override float Height { get { return call.On && Others != null ? 212 : 172; } }
    public override Color Accent { get { return Color.FromArgb(150, 160, 255); } }

    public override void Opened() { sound.Read(); }
    public override void EachSecond() { sound.Read(); }
    public override string Moving() { return call.On ? ((int)(DateTime.Now - call.Since).TotalSeconds).ToString() : ""; }

    // Discord's own sound, which is what the others say.
    SoundLevel Others
    {
        get
        {
            return sound.Levels.Find(one => one.Key.IndexOf('\\') > 0
                && Path.GetFileName(one.Key).StartsWith("discord", StringComparison.OrdinalIgnoreCase));
        }
    }

    public override void AddButtons(List<NotchButton> all)
    {
        if (call.Program.Length > 0) Add(all, App, open);
        if (!call.On) return;
        SoundLevel me = sound.Microphone, them = Others;
        if (me != null) Add(all, Me, delegate { sound.Mute(me); });
        if (them == null) return;
        Add(all, Them, delegate { sound.Mute(them); });
        AddSlider(all, Loud, them.Level, delegate(float level) { sound.SetLevel(them, level); });
    }

    public override void Draw(NotchPen pen)
    {
        if (call.Program.Length > 0) pen.RoundButton(App, "\uE8A7", "Open", NotchPen.Soft, NotchPen.White);
        if (!call.On)
        {
            string later = "Join one, and its time and buttons show here";
            pen.Write("Not in a call", pen.Large, NotchPen.White, 24, 70, 420, 28);
            pen.Write(later, pen.Text, NotchPen.Quiet, 24, 98, 420, 20);
            return;
        }
        pen.Write("In a call", pen.Strong, pen.Accent, 24, 60, 240, 22);
        pen.Write(Length(DateTime.Now - call.Since), pen.Huge, NotchPen.White, 18, 78, 262, 72);
        SoundLevel me = sound.Microphone, them = Others;
        string mine = me != null && me.Muted ? "You're muted" : "Mute me";
        if (me != null) DrawSwitch(pen, Me, me.Muted ? "\uF781" : "\uE720", mine, me.Muted);
        if (them == null) return;
        DrawSwitch(pen, Them, MixerPage.SpeakerGlyph(them), them.Muted ? "Silenced" : "Silence them", them.Muted);
        pen.Write("Others", pen.Text, NotchPen.Quiet, 24, 173, 64, 24);
        pen.Slider(Loud, them.Level, them.Muted ? NotchPen.Quiet : pen.Accent, OverSlider(pen, Loud));
        string level = Math.Round(them.Level * 100) + "%";
        pen.Write(level, pen.Small, NotchPen.Quiet, new RectangleF(476, 173, 60, 24), NotchPen.Right);
    }

    static void DrawSwitch(NotchPen pen, RectangleF area, string glyph, string words, bool off)
    {
        pen.RoundButton(area, glyph, words, off ? NotchPen.Red : pen.Accent, NotchPen.Dark);
    }
}
