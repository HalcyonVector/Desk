// What moves over the wallpaper. Each drop and light has a formula for its place or brightness at a moment, and Windows
// works all of them out from one clock. Turning that clock slowly keeps the graphics card nearly idle.
// The page chooses the effects and says where the lights of the picture are, as parts of the screen from 0 to 1.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using Windows.UI.Composition;

class LifeScenes
{
    const float UsualArea = 1920f * 1080f; // the counts are for a screen this size
    const float Round = 600; // seconds until the clock starts again. Every movement fits in it a whole number of times
    static readonly int[] Petals = { 0xF7C9D4, 0xF3B3C3, 0xFBDFE5 };

    readonly Compositor make;
    readonly ContainerVisual stage;
    readonly CompositionPropertySet clock;
    readonly Random random = new Random();
    readonly float wide, high, scale;

    // How often the clock has to turn for this to look right.
    public int FramesPerSecond { get; private set; }

    public LifeScenes(Compositor compositor, ContainerVisual stage, Size size)
    {
        make = compositor;
        this.stage = stage;
        clock = compositor.CreatePropertySet();
        clock.InsertScalar("Now", 0);
        wide = size.Width;
        high = size.Height;
        scale = high / 1080f;
    }

    public void TurnTo(double seconds) { clock.InsertScalar("Now", (float)(seconds % Round)); }

    public void Add(Dictionary<string, object> effect)
    {
        switch (effect["kind"] as string)
        {
            case "rain": Needs(30); Rain(IsOn(effect, "heavy")); break;
            case "snow": Needs(24); Snow(); break;
            case "petals": Needs(24); FallingPetals(); break;
            case "embers": Needs(20); Embers(); break;
            case "fog": Needs(12); Fog(effect); break;
            case "lights": Needs(12); Lights(effect); break;
            case "pulse": Needs(15); Pulse(effect); break;
            case "lightning": Needs(24); Lightning(); break;
        }
    }

    void Needs(int frames) { FramesPerSecond = Math.Max(FramesPerSecond, frames); }

    /* ---------- the effects ---------- */

    // In the formulas, p runs from 0 to 1 again and again, and a, b, c... are the numbers given after them.
    void Rain(bool heavy)
    {
        float lean = heavy ? .2f : .11f;
        for (int i = Count(heavy ? 420 : 260); i > 0; i--)
        {
            float near = Part();
            float length = (18 + near * 34) * scale, x = Between(0, 1.2f) * wide, far = high + length * 2;
            var drop = Sprite(new Vector2(1.2f + near * 1.3f, length), FadeDown(0xDCE6F0, .24f + near * .34f));
            drop.RotationAngle = lean;
            float seconds = far / ((800 + near * 850) * scale);
            Run(drop, "Offset", seconds, Part(), "Vector3(a - p * b, p * c - d, 0)", x, far * lean, far, length);
        }
    }

    void Snow()
    {
        for (int i = Count(190); i > 0; i--)
        {
            float near = (float)Math.Pow(Part(), 1.6), size = (5 + near * 10) * scale;
            float x = Between(-.1f, 1) * wide, sway = Between(8, 26) * scale, turns = random.Next(2, 5);
            var flake = Sprite(new Vector2(size), Glow(0xFFFFFF, .95f, .45f));
            flake.Opacity = .55f + near * .45f;
            Run(flake, "Offset", high / ((22 + near * 50) * scale), Part(),
                "Vector3(a + p * b + Sin(p * c * turn) * d, p * (e + 20) - 10, 0)", x, wide * .1f, turns, sway, high);
        }
    }

    void FallingPetals()
    {
        for (int i = Count(26); i > 0; i--)
        {
            float size = Between(9, 16) * scale, x = Between(-.35f, 1) * wide, sway = Between(20, 46) * scale;
            var shape = make.CreateSpriteShape(make.CreateEllipseGeometry());
            ((CompositionEllipseGeometry)shape.Geometry).Radius = new Vector2(size / 2, size / 4);
            shape.Offset = new Vector2(size / 2, size / 2);
            shape.FillBrush = make.CreateColorBrush(Colour(Petals[i % Petals.Length], .88f));
            var petal = make.CreateShapeVisual();
            petal.Size = new Vector2(size);
            petal.CenterPoint = new Vector3(size / 2, size / 2, 0);
            petal.Shapes.Add(shape);
            stage.Children.InsertAtTop(petal);
            Run(petal, "Offset", high / (Between(28, 50) * scale), Part(),
                "Vector3(a + p * b + Sin(p * 4 * turn) * c, p * (d + 40) - 20, 0)", x, wide * .3f, sway, high);
            Run(petal, "RotationAngle", Between(4, 9), Part(), "p * turn");
            Run(petal, "Scale", Between(2.4f, 5), Part(), "Vector3(1, 0.65 + 0.35 * Sin(p * turn), 1)");
        }
    }

    void Embers()
    {
        for (int i = Count(64); i > 0; i--)
        {
            float x = Part() * wide, y = Between(.72f, 1.02f) * high, rise = Between(170, 460) * scale;
            float sway = Between(8, 24) * scale, size = Between(9, 21) * scale, seconds = Between(5, 10), phase = Part();
            var ember = Sprite(new Vector2(size), Glow(0xFFA24F, 1, .22f));
            Run(ember, "Offset", seconds, phase, "Vector3(a + Sin(p * 2 * turn) * b, c - p * d, 0)", x, sway, y, rise);
            Run(ember, "Opacity", seconds, phase, "Sin(p * turn / 2) * (0.8 + 0.2 * Sin(p * 9 * turn))");
        }
    }

    // Long, flat, very faint patches that pass over each other.
    void Fog(Dictionary<string, object> effect)
    {
        float top = Number(effect, "top") * high, deep = Number(effect, "bottom") * high - top;
        float strength = Number(effect, "strength");
        int colour = (int)Number(effect, "colour");
        for (int i = 0; i < 18; i++)
        {
            var size = new Vector2(Between(.45f, .95f) * wide, Between(.35f, .7f) * deep);
            float y = top + Part() * (deep - size.Y), lift = Between(4, 14) * scale;
            var patch = Sprite(size, Glow(colour, .36f * strength, .5f));
            Run(patch, "Offset", Between(80, 170), Part(),
                "Vector3(p * a - b, c + Sin(p * 3 * turn) * d, 0)", wide + size.X, size.X, y, lift);
        }
    }

    void Lights(Dictionary<string, object> effect)
    {
        float size = Number(effect, "size") * 2 * scale;
        foreach (var light in ((IEnumerable)effect["at"]).Cast<Dictionary<string, object>>())
        {
            float own = size * Between(.8f, 1.6f);
            var glow = Sprite(new Vector2(own), Glow((int)Number(light, "colour"), .95f, .2f));
            glow.Offset = new Vector3(Number(light, "x") * wide - own / 2, Number(light, "y") * high - own / 2, 0);
            Run(glow, "Opacity", Between(3.5f, 12), Part(), "Pow(Max(0, Sin(p * turn)), 3)");
        }
        if (!IsOn(effect, "shooting")) return;
        Needs(24);
        foreach (float seconds in new[] { 40f, 66f, 86f }) ShootingStar(seconds);
    }

    // It crosses in under a second, and the rest of its time nothing shows.
    void ShootingStar(float every)
    {
        float way = Between(.25f, .6f), far = wide * .26f, times = every / .9f, phase = Part();
        float x = Between(.08f, .7f) * wide, y = Between(.03f, .22f) * high;
        var line = Sprite(new Vector2(130 * scale, 2.2f * scale), FadeAcross(0xFFFFFF, .95f));
        line.RotationAngle = way;
        Run(line, "Offset", every, phase, "Vector3(a + Min(1, p * e) * c, b + Min(1, p * e) * d, 0)",
            x, y, (float)Math.Cos(way) * far, (float)Math.Sin(way) * far, times);
        Run(line, "Opacity", every, phase, "p * a < 1 ? Sin(p * a * turn / 2) : 0", times);
    }

    // The sky lights up at once and goes dark slowly, without blinking. Three rhythms, so it never feels regular.
    void Lightning()
    {
        foreach (float every in new[] { 23f, 37f, 60f })
        {
            float size = wide * 1.3f, x = Between(.15f, .85f) * wide;
            var sky = Sprite(new Vector2(size, high * 1.5f), Glow(0xCED2FF, .5f, .55f));
            sky.Offset = new Vector3(x - size / 2, -high * .75f, 0);
            Run(sky, "Opacity", every, Part(), "p * a < 0.06 ? p * a / 0.06 : Square(Max(0, 1 - (p * a - 0.06) / 0.9))", every);
        }
    }

    // One large light that breathes.
    void Pulse(Dictionary<string, object> effect)
    {
        float size = Number(effect, "size") * wide;
        var glow = Sprite(new Vector2(size), Glow((int)Number(effect, "colour"), .5f, .4f));
        glow.Offset = new Vector3(Number(effect, "x") * wide - size / 2, Number(effect, "y") * high - size / 2, 0);
        Run(glow, "Opacity", 4.4f, 0, "0.5 + 0.5 * Sin(p * turn)");
    }

    /* ---------- drawing ---------- */

    SpriteVisual Sprite(Vector2 size, CompositionBrush brush)
    {
        var sprite = make.CreateSpriteVisual();
        sprite.Size = size;
        sprite.Brush = brush;
        stage.Children.InsertAtTop(sprite);
        return sprite;
    }

    // Round and soft: full in the middle, and `half` as strong a third of the way out.
    CompositionBrush Glow(int colour, float strength, float half)
    {
        var brush = make.CreateRadialGradientBrush();
        brush.ColorStops.Add(make.CreateColorGradientStop(0, Colour(colour, strength)));
        brush.ColorStops.Add(make.CreateColorGradientStop(.34f, Colour(colour, strength * half)));
        brush.ColorStops.Add(make.CreateColorGradientStop(1, Colour(colour, 0)));
        return brush;
    }

    CompositionBrush FadeDown(int colour, float strength) { return Fade(colour, strength, new Vector2(0, 1)); }
    CompositionBrush FadeAcross(int colour, float strength) { return Fade(colour, strength, new Vector2(1, 0)); }

    CompositionBrush Fade(int colour, float strength, Vector2 end)
    {
        var brush = make.CreateLinearGradientBrush();
        brush.StartPoint = Vector2.Zero;
        brush.EndPoint = end;
        brush.ColorStops.Add(make.CreateColorGradientStop(0, Colour(colour, 0)));
        brush.ColorStops.Add(make.CreateColorGradientStop(1, Colour(colour, strength)));
        return brush;
    }

    static Windows.UI.Color Colour(int rgb, float strength)
    {
        byte alpha = (byte)Math.Round(255 * Math.Max(0, Math.Min(1, strength)));
        return Windows.UI.Color.FromArgb(alpha, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    }

    /* ---------- moving ---------- */

    void Run(Visual visual, string property, float seconds, float phase, string formula, params float[] numbers)
    {
        float times = Math.Max(1, (float)Math.Round(Round / seconds));
        // Whole words only: "p" and "a" are also letters of the functions' names.
        string full = System.Text.RegularExpressions.Regex.Replace(formula, @"\bp\b", "Mod(clock.Now * often + phase, 1)");
        var moves = make.CreateExpressionAnimation(full);
        moves.SetReferenceParameter("clock", clock);
        moves.SetScalarParameter("often", times / Round);
        moves.SetScalarParameter("phase", phase);
        if (formula.Contains("turn")) moves.SetScalarParameter("turn", (float)Math.PI * 2);
        for (int i = 0; i < numbers.Length; i++) moves.SetScalarParameter(((char)('a' + i)).ToString(), numbers[i]);
        visual.StartAnimation(property, moves);
    }

    float Part() { return (float)random.NextDouble(); }
    float Between(float low, float high) { return low + Part() * (high - low); }
    int Count(int usual) { return (int)Math.Round(usual * Math.Max(.5f, Math.Min(1.6f, wide * high / UsualArea))); }

    static float Number(Dictionary<string, object> from, string name) { return Convert.ToSingle(from[name]); }
    static bool IsOn(Dictionary<string, object> from, string name)
    {
        object value;
        return from.TryGetValue(name, out value) && value is bool && (bool)value;
    }
}
