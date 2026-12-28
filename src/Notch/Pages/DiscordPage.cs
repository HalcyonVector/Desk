// A Discord call: how long it has lasted, muting, and how loud the others are.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

class DiscordPage : NotchPage
{
    static readonly RectangleF Me = new RectangleF(24, 116, 164, 40), Them = new RectangleF(198, 116, 164, 40);
    static readonly RectangleF AppInCall = new RectangleF(372, 116, 164, 40), Loud = new RectangleF(112, 178, 356, 4);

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
    public override float Height { get { return call.On && Others != null ? 204 : 174; } }

    public override void Opened() { sound.Read(); }
    public override void EachSecond() { sound.Read(); }
    public override string Moving() { return call.On ? ((int)(DateTime.Now - call.Since).TotalSeconds).ToString() : ""; }

    RectangleF App { get { return call.On ? AppInCall : Me; } }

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
        string first = call.On ? "In a call" : "Not in a call";
        string second = call.On ? Length(DateTime.Now - call.Since) : "Its time and controls show here once you join one";
        pen.Write(first, pen.Large, NotchPen.White, 24, 56, 512, 28);
        pen.Write(second, pen.Text, call.On ? NotchPen.Mint : NotchPen.Quiet, 24, 84, 512, 20);
        if (call.Program.Length > 0) DrawSwitch(pen, App, "\uE8A7", "Open Discord", false);
        if (!call.On) return;
        SoundLevel me = sound.Microphone, them = Others;
        string mine = me != null && me.Muted ? "You are muted" : "Mute me";
        if (me != null) DrawSwitch(pen, Me, me.Muted ? "\uF781" : "\uE720", mine, me.Muted);
        if (them == null) return;
        DrawSwitch(pen, Them, MixerPage.SpeakerGlyph(them), them.Muted ? "Others are silent" : "Silence others", them.Muted);
        pen.Write("Others", pen.Text, NotchPen.Quiet, 24, 168, 80, 24);
        pen.Slider(Loud, them.Level, them.Muted ? NotchPen.Quiet : NotchPen.Mint, OverSlider(pen, Loud));
        string level = Math.Round(them.Level * 100) + "%";
        pen.Write(level, pen.Small, NotchPen.Quiet, new RectangleF(476, 168, 60, 24), NotchPen.Right);
    }

    static void DrawSwitch(NotchPen pen, RectangleF area, string glyph, string words, bool on)
    {
        var color = on ? NotchPen.Red : NotchPen.White;
        pen.Fill(area, 11, pen.IsOver(area) ? NotchPen.Soft : NotchPen.Faint);
        pen.Write(glyph, pen.Glyph, color, new RectangleF(area.X + 8, area.Y, 30, area.Height), NotchPen.Middle);
        pen.Write(words, pen.Text, color, area.X + 40, area.Y, area.Width - 46, area.Height);
    }
}
