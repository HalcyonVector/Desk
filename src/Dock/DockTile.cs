// Puts a Windows icon on a square tile like the ones the page draws, so every app on the dock matches.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

static class DockTile
{
    const int Size = 160;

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
                float light;
                Rectangle drawn = Measure(icon, out light);
                bool padded = Math.Max(drawn.Width, drawn.Height) < icon.Width / 2;
                if (!padded || size == 48) return Draw(icon, drawn, light);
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

    static Bitmap Draw(Bitmap icon, Rectangle drawn, float light)
    {
        var tile = new Bitmap(Size, Size, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(tile))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.Clear(light > .8f ? Color.FromArgb(35, 41, 45) : Color.FromArgb(243, 241, 236));
            if (drawn.IsEmpty) return tile;
            float scale = Size * .68f / Math.Max(drawn.Width, drawn.Height);
            float width = drawn.Width * scale, height = drawn.Height * scale;
            g.DrawImage(icon, new RectangleF((Size - width) / 2, (Size - height) / 2, width, height), drawn, GraphicsUnit.Pixel);
        }
        return tile;
    }

    // The part of the icon that isn't empty, and how light it is from 0 to 1.
    static Rectangle Measure(Bitmap icon, out float light)
    {
        var data = icon.LockBits(new Rectangle(Point.Empty, icon.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var pixels = new int[icon.Width * icon.Height];
        Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
        icon.UnlockBits(data);
        int left = icon.Width, top = icon.Height, right = -1, bottom = -1, count = 0;
        double sum = 0;
        for (int i = 0; i < pixels.Length; i++)
        {
            var color = Color.FromArgb(pixels[i]);
            if (color.A < 40) continue;
            int x = i % icon.Width, y = i / icon.Width;
            left = Math.Min(left, x);
            right = Math.Max(right, x);
            top = Math.Min(top, y);
            bottom = Math.Max(bottom, y);
            sum += (color.R * .21 + color.G * .72 + color.B * .07) / 255;
            count++;
        }
        light = count == 0 ? 0 : (float)(sum / count);
        return count == 0 ? Rectangle.Empty : Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
    }
}
