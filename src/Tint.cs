// The colour Desk takes from the wallpaper. The page chooses it; the dock and the notch draw with it.
using System;
using System.Drawing;
using System.IO;

static class Tint
{
    static readonly string SavedFile = Path.Combine(Program.Data, "tint.txt");
    static readonly Color Usual = Color.FromArgb(142, 224, 203);
    static Color now = Remembered();

    public static Color Now { get { return now; } }

    // Gives true when it is another colour than before.
    public static bool Take(string hex)
    {
        Color next;
        if (!TryRead(hex, out next) || next.ToArgb() == now.ToArgb()) return false;
        now = next;
        try { File.WriteAllText(SavedFile, hex); }
        catch (IOException) { } // only for the next start
        return true;
    }

    // The colour from last time, so nothing changes colour while the page loads.
    static Color Remembered()
    {
        Color saved;
        try { return File.Exists(SavedFile) && TryRead(File.ReadAllText(SavedFile).Trim(), out saved) ? saved : Usual; }
        catch (IOException) { return Usual; }
    }

    static bool TryRead(string hex, out Color color)
    {
        int value;
        color = Usual;
        if (hex == null || hex.Length != 7 || hex[0] != '#') return false;
        var style = System.Globalization.NumberStyles.HexNumber;
        if (!int.TryParse(hex.Substring(1), style, null, out value)) return false;
        color = Color.FromArgb(255, Color.FromArgb(value));
        return true;
    }
}
