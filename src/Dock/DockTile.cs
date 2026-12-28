// Puts a Windows icon on a dark square tile like the ones the page draws, so every app on the dock matches.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

static class DockTile
{
    const int Size = 160;
    const float Seen = .3f, Enough = .08f; // how light a part must be to show on a dark tile, and how much of the icon that needs
    static readonly Color Dark = Color.FromArgb(41, 48, 53), Light = Color.FromArgb(243, 241, 236);

    // read: gives the icon at a size. Windows pads old, small icons into a mostly empty square, so then its small one is used.
    public static Bitmap From(Func<int, byte[]> read)
    {
        foreach (int size in new[] { 256, 48 })
        {
            byte[] png = read(size);
            if (png == null) return null;
            using (var bytes = new MemoryStream(png))
            using (var icon = new Bitmap(bytes))
            {
                bool shows;
                Rectangle drawn = Measure(icon, out shows);
                bool padded = Math.Max(drawn.Width, drawn.Height) < icon.Width / 2;
                if (!padded || size == 48) return Draw(icon, drawn, shows);
            }
        }
        return null;
    }

    public static byte[] Png(Func<int, byte[]> read)
    {
        using (var tile = From(read))
        using (var bytes = new MemoryStream())
        {
            if (tile == null) return null;
            tile.Save(bytes, ImageFormat.Png);
            return bytes.ToArray();
        }
    }

    // Takes the plain dark tile away again, so the dock can stand the icon on a tile of its own shade.
    // Only what joins up with the edges goes: the same colour inside a logo stays.
    public static void LiftOff(Bitmap tile)
    {
        var data = tile.LockBits(new Rectangle(Point.Empty, tile.Size), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
        int width = tile.Width, height = tile.Height;
        var pixels = new int[width * height];
        Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
        var next = new Stack<int>(new[] { 0, width - 1, pixels.Length - width, pixels.Length - 1 });
        while (next.Count > 0)
        {
            int at = next.Pop();
            if (!IsTile(pixels[at])) continue;
            pixels[at] = 0;
            int x = at % width;
            if (x > 0) next.Push(at - 1);
            if (x < width - 1) next.Push(at + 1);
            if (at >= width) next.Push(at - width);
            if (at < pixels.Length - width) next.Push(at + width);
        }
        Marshal.Copy(pixels, 0, data.Scan0, pixels.Length);
        tile.UnlockBits(data);
    }

    // The page's own dark tiles are a gradient a few steps around the same shade.
    static bool IsTile(int pixel)
    {
        const int Near = 7;
        var color = Color.FromArgb(pixel);
        return color.A == 255 && Math.Abs(color.R - Dark.R) <= Near && Math.Abs(color.G - Dark.G) <= Near
            && Math.Abs(color.B - Dark.B) <= Near;
    }

    static Bitmap Draw(Bitmap icon, Rectangle drawn, bool shows)
    {
        var tile = new Bitmap(Size, Size, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(tile))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.Clear(shows ? Dark : Light);
            if (drawn.IsEmpty) return tile;
            float scale = Size * .68f / Math.Max(drawn.Width, drawn.Height);
            float width = drawn.Width * scale, height = drawn.Height * scale;
            g.DrawImage(icon, new RectangleF((Size - width) / 2, (Size - height) / 2, width, height), drawn, GraphicsUnit.Pixel);
        }
        return tile;
    }

    // The part of the icon that isn't empty, and whether enough of it shows on a dark tile. A black logo wouldn't.
    static Rectangle Measure(Bitmap icon, out bool shows)
    {
        var data = icon.LockBits(new Rectangle(Point.Empty, icon.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var pixels = new int[icon.Width * icon.Height];
        Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
        icon.UnlockBits(data);
        int left = icon.Width, top = icon.Height, right = -1, bottom = -1, count = 0, seen = 0;
        for (int i = 0; i < pixels.Length; i++)
        {
            var color = Color.FromArgb(pixels[i]);
            if (color.A < 40) continue;
            int x = i % icon.Width, y = i / icon.Width;
            left = Math.Min(left, x);
            right = Math.Max(right, x);
            top = Math.Min(top, y);
            bottom = Math.Max(bottom, y);
            if (Math.Max(color.R, Math.Max(color.G, color.B)) > Seen * 255) seen++;
            count++;
        }
        shows = seen > count * Enough;
        return count == 0 ? Rectangle.Empty : Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
    }
}
