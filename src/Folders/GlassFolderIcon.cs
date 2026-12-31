// Draws a glass folder with the newest files standing in it, and writes it as a Windows icon.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

static class GlassFolderIcon
{
    const float Whole = 256; // everything below is measured on an icon this wide
    static readonly int[] Sizes = { 16, 20, 24, 32, 40, 48, 64, 96, 128, 256 };
    static readonly Color Plain = Color.FromArgb(150, 190, 205);
    static readonly RectangleF FrontArea = new RectangleF(12, 116, 232, 116);

    // The middle one is the newest and stands in front. Where: its centre, and how far it leans.
    static readonly float[][] Places = { new[] { 128f, 82, 0 }, new[] { 72f, 92, -9 }, new[] { 184f, 92, 9 } };

    public static string Place { get { return Path.Combine(Program.Data, "folder-icons"); } }

    // pictures: PNG files, newest first. Null stands for a file without one. symbol: shown on the front, or null.
    public static string Draw(byte[][] pictures, string symbol)
    {
        Directory.CreateDirectory(Place);
        // A new name each time, because Windows remembers icons by their name.
        string file = Path.Combine(Place, Guid.NewGuid().ToString("N") + ".ico");
        var images = pictures.Select(Open).ToArray();
        try { File.WriteAllBytes(file, Pack(Sizes.Select(size => Png(size, images, symbol)).ToArray())); }
        finally { foreach (var image in images) if (image != null) image.Dispose(); }
        return file;
    }

    // File Explorer itself on the dock: sheets in its own yellow and blue instead of anyone's files.
    static readonly Lazy<Bitmap> explorer = new Lazy<Bitmap>(delegate
    {
        var sheets = new[] { Color.FromArgb(255, 201, 72), Color.FromArgb(64, 156, 240), Color.FromArgb(120, 214, 226) }.Select(Blank).ToArray();
        try { return Open(Png((int)Whole, sheets, null)); }
        finally { foreach (var sheet in sheets) sheet.Dispose(); }
    });
    public static Bitmap Explorer { get { return explorer.Value; } }

    static Bitmap Blank(Color colour)
    {
        var sheet = new Bitmap(88, 112);
        using (var g = Graphics.FromImage(sheet))
        using (var fill = new LinearGradientBrush(new Rectangle(0, 0, 88, 112), Paler(colour), colour, 90f)) g.FillRectangle(fill, 0, 0, 88, 112);
        return sheet;
    }

    static Bitmap Open(byte[] png)
    {
        if (png == null) return null;
        using (var stream = new MemoryStream(png))
        using (var image = Image.FromStream(stream)) return new Bitmap(image);
    }

    static byte[] Png(int size, Bitmap[] images, string symbol)
    {
        using (var canvas = new Bitmap(size, size, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(canvas))
        using (var stream = new MemoryStream())
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.ScaleTransform(size / Whole, size / Whole);
            float line = Math.Max(2.4f, Whole / size);
            Paint(g, images, line);
            if (symbol != null) Symbol(g, symbol, IsPale(canvas), line);
            canvas.Save(stream, ImageFormat.Png);
            return stream.ToArray();
        }
    }

    static void Paint(Graphics g, Bitmap[] images, float line)
    {
        var colours = images.Select(ColourOf).Where(colour => !colour.IsEmpty).ToArray();
        var main = colours.Length > 0 ? colours[0] : Plain;
        using (var back = Back())
        using (var fill = new LinearGradientBrush(new PointF(0, 30), new PointF(0, 230), Faded(Paler(main), 150), Faded(main, 190)))
        {
            g.FillPath(fill, back);
            Outline(g, back, line);
        }
        Sheets(g, images, line);
        using (var front = Rounded(FrontArea, 24)) Front(g, front, images, main, line);
    }

    // Whether the glass front came out light, so the symbol on it has to be dark.
    static bool IsPale(Bitmap canvas)
    {
        const int Across = 8;
        const float Pale = .62f;
        float step = canvas.Width / (float)Across, middle = canvas.Height * (FrontArea.Top + FrontArea.Height / 2) / Whole;
        return Enumerable.Range(1, Across - 1).Average(i => canvas.GetPixel((int)(i * step), (int)middle).GetBrightness()) > Pale;
    }

    static FontFamily SymbolFont()
    {
        try { return new FontFamily("Segoe Fluent Icons"); }
        catch (ArgumentException) { return new FontFamily("Segoe MDL2 Assets"); } // Windows 10, with the same letters
    }

    static void Symbol(Graphics g, string symbol, bool onPale, float line)
    {
        var ink = onPale ? Color.FromArgb(38, 62, 80) : Color.White;
        var around = onPale ? Color.FromArgb(150, Color.White) : Color.FromArgb(120, 10, 24, 34);
        using (var fluent = SymbolFont())
        using (var centred = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        using (var shape = new GraphicsPath())
        using (var fill = new SolidBrush(ink))
        using (var edge = new Pen(around, 5 + line * 2) { LineJoin = LineJoin.Round })
        {
            shape.AddString(symbol, fluent, 0, 84, FrontArea, centred);
            g.DrawPath(edge, shape);
            g.FillPath(fill, shape);
        }
    }

    static void Sheets(Graphics g, Bitmap[] images, float line)
    {
        for (int i = images.Length - 1; i >= 0; i--) Sheet(g, images[i], Places[i], line);
    }

    // Frosted: the files behind it show as soft colour, spread over the whole front.
    static void Front(Graphics g, GraphicsPath front, Bitmap[] images, Color main, float line)
    {
        var before = g.Save();
        g.SetClip(front, CombineMode.Intersect);
        using (var glass = new SolidBrush(Faded(Paler(main), 150))) g.FillPath(glass, front);
        if (images.Length > 0) Frost(g, images);
        using (var veil = new LinearGradientBrush(new PointF(0, 115), new PointF(0, 234), Color.FromArgb(112, Color.White), Color.FromArgb(18, Color.White)))
            g.FillRectangle(veil, FrontArea);
        g.Restore(before);
        Outline(g, front, line);
    }

    // Shrinking the files to a few dots and stretching those is a blur that costs next to nothing.
    static void Frost(Graphics g, Bitmap[] images)
    {
        const int Across = 9, Down = 5;
        var seen = new RectangleF(24, 40, 208, 92);
        using (var files = new Bitmap(256, 256, PixelFormat.Format32bppPArgb))
        using (var dots = new Bitmap(Across, Down, PixelFormat.Format32bppPArgb))
        using (var edge = new ImageAttributes())
        {
            using (var pen = Graphics.FromImage(files)) Sheets(pen, images, 1);
            using (var pen = Graphics.FromImage(dots))
            {
                pen.InterpolationMode = InterpolationMode.HighQualityBicubic;
                pen.DrawImage(files, new RectangleF(0, 0, Across, Down), seen, GraphicsUnit.Pixel);
            }
            edge.SetWrapMode(WrapMode.TileFlipXY);
            edge.SetColorMatrix(new ColorMatrix { Matrix33 = .82f });
            g.DrawImage(dots, Rectangle.Round(FrontArea), 0, 0, Across, Down, GraphicsUnit.Pixel, edge);
        }
    }

    // The dark line keeps the glass visible on a white window, and the light one on a dark window.
    static void Outline(Graphics g, GraphicsPath path, float line)
    {
        using (var dark = new Pen(Color.FromArgb(48, 10, 24, 34), line * 2)) g.DrawPath(dark, path);
        using (var light = new Pen(Color.FromArgb(225, Color.White), line)) g.DrawPath(light, path);
    }

    static void Sheet(Graphics g, Bitmap image, float[] place, float line)
    {
        const float Width = 88, Height = 112;
        var before = g.Save();
        g.TranslateTransform(place[0], place[1]);
        g.RotateTransform(place[2]);
        var area = new RectangleF(-Width / 2, -Height / 2, Width, Height);
        using (var path = Rounded(area, 11))
        using (var paper = new SolidBrush(Color.FromArgb(236, 241, 243)))
        {
            g.FillPath(paper, path);
            var inside = g.Save();
            g.SetClip(path, CombineMode.Intersect);
            if (image != null && HasClearCorner(image)) g.DrawImage(image, -36, -46, 72, 72);
            else if (image != null) g.DrawImage(image, area, Middle(image, Width / Height), GraphicsUnit.Pixel);
            g.Restore(inside);
            Outline(g, path, line);
        }
        g.Restore(before);
    }

    static RectangleF Middle(Bitmap image, float shape)
    {
        float width = Math.Min(image.Width, image.Height * shape);
        return new RectangleF((image.Width - width) / 2, 0, width, image.Height);
    }

    // An icon rather than a photo.
    static bool HasClearCorner(Bitmap image)
    {
        int right = image.Width - 1, bottom = image.Height - 1;
        return new[] { image.GetPixel(0, 0), image.GetPixel(right, 0), image.GetPixel(0, bottom), image.GetPixel(right, bottom) }.Any(pixel => pixel.A < 128);
    }

    static GraphicsPath Back()
    {
        const float Round = 34; // twice the corner's radius
        var path = new GraphicsPath();
        path.AddArc(20, 34, Round, Round, 180, 90);
        path.AddLine(40, 34, 88, 34);
        path.AddBezier(88, 34, 102, 34, 102, 52, 116, 52);
        path.AddArc(236 - Round, 52, Round, Round, 270, 90);
        path.AddArc(236 - Round, 226 - Round, Round, Round, 0, 90);
        path.AddArc(20, 226 - Round, Round, Round, 90, 90);
        path.CloseFigure();
        return path;
    }

    static GraphicsPath Rounded(RectangleF area, float radius)
    {
        float round = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(area.Left, area.Top, round, round, 180, 90);
        path.AddArc(area.Right - round, area.Top, round, round, 270, 90);
        path.AddArc(area.Right - round, area.Bottom - round, round, round, 0, 90);
        path.AddArc(area.Left, area.Bottom - round, round, round, 90, 90);
        path.CloseFigure();
        return path;
    }

    static Color Faded(Color colour, int alpha) { return Color.FromArgb(alpha, colour); }

    static Color Paler(Color colour) { return Color.FromArgb((colour.R * 2 + 255) / 3, (colour.G * 2 + 255) / 3, (colour.B * 2 + 255) / 3); }

    // The same rule as colourOf in folder-facts.js: vivid parts count most. Empty for a grey or missing picture.
    static Color ColourOf(Bitmap image)
    {
        const int Side = 14;
        const double Bright = 214, LeastVivid = 6;
        if (image == null) return Color.Empty;
        double red = 0, green = 0, blue = 0, weight = 0;
        using (var small = new Bitmap(image, Side, Side))
            for (int i = 0; i < Side * Side; i++)
            {
                var pixel = small.GetPixel(i % Side, i / Side);
                double vivid = (Math.Max(pixel.R, Math.Max(pixel.G, pixel.B)) - Math.Min(pixel.R, Math.Min(pixel.G, pixel.B))) * pixel.A / 255.0;
                red += pixel.R * vivid;
                green += pixel.G * vivid;
                blue += pixel.B * vivid;
                weight += vivid;
            }
        if (weight < Side * Side * LeastVivid) return Color.Empty;
        double scale = Bright / Math.Max(red, Math.Max(green, blue));
        return Color.FromArgb((int)(red * scale), (int)(green * scale), (int)(blue * scale));
    }

    // An .ico file: a short list of the sizes, and then each picture as a PNG.
    static byte[] Pack(byte[][] pictures)
    {
        const int Head = 6, Entry = 16;
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write((short)0);
            writer.Write((short)1);
            writer.Write((short)pictures.Length);
            int place = Head + Entry * pictures.Length;
            for (int i = 0; i < pictures.Length; i++)
            {
                byte side = (byte)(Sizes[i] % 256); // 256 is written as 0
                writer.Write(side);
                writer.Write(side);
                writer.Write((short)0);
                writer.Write((short)1);
                writer.Write((short)32);
                writer.Write(pictures[i].Length);
                writer.Write(place);
                place += pictures[i].Length;
            }
            foreach (var picture in pictures) writer.Write(picture);
            return stream.ToArray();
        }
    }
}
