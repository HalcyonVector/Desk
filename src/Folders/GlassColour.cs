// The one strong colour a glass folder gets: the main hue of its picture, or one chosen by its name.
using System;
using System.Drawing;
using System.Linq;

static class GlassColour
{
    const float Rich = .68f, Middling = .54f; // the saturation and lightness every folder shares, so only the hue differs

    public static Color Of(Bitmap picture, string name)
    {
        float hue = picture == null ? -1 : MainHue(picture);
        return FromHue(hue >= 0 ? hue : HueOf(name));
    }

    // The hue that covers most of the picture, counting vivid parts most. Averaging would turn a colourful page brown.
    static float MainHue(Bitmap picture)
    {
        const int Side = 32, Groups = 24;
        const double LeastVivid = 5; // an almost grey picture says nothing
        var weights = new double[Groups];
        using (var small = new Bitmap(picture, Side, Side))
            for (int i = 0; i < Side * Side; i++)
            {
                var pixel = small.GetPixel(i % Side, i / Side);
                int vivid = Math.Max(pixel.R, Math.Max(pixel.G, pixel.B)) - Math.Min(pixel.R, Math.Min(pixel.G, pixel.B));
                weights[(int)(pixel.GetHue() / 360 * Groups) % Groups] += vivid * pixel.A / 255.0;
            }
        if (weights.Sum() < Side * Side * LeastVivid) return -1;
        return (Array.IndexOf(weights, weights.Max()) + .5f) * 360 / Groups;
    }

    // Always the same for the same name, unlike GetHashCode.
    static float HueOf(string name)
    {
        const int Steps = 12;
        uint hash = 2166136261;
        foreach (char letter in name.ToLowerInvariant()) hash = (hash ^ letter) * 16777619;
        return (hash >> 8) % Steps * 360f / Steps;
    }

    static Color FromHue(float hue)
    {
        float strength = Rich * Math.Min(Middling, 1 - Middling);
        Func<int, int> part = n =>
        {
            float k = (n + hue / 30) % 12;
            return (int)(255 * (Middling - strength * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1))));
        };
        return Color.FromArgb(part(0), part(8), part(4));
    }

    public static Color Faded(Color colour, int alpha) { return Color.FromArgb(alpha, colour); }

    // toward: 1 is all of the other colour.
    public static Color Mixed(Color colour, Color other, float toward)
    {
        Func<int, int, int> between = (from, to) => (int)(from + (to - from) * toward);
        return Color.FromArgb(between(colour.R, other.R), between(colour.G, other.G), between(colour.B, other.B));
    }
}
