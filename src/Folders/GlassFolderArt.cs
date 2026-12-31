// Draws the glass folder itself: a dark back with a tab, what stands in it, and a front of coloured glass.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;

// What one icon shows.
class GlassLook
{
    public Color Colour;
    public Bitmap Cover; // a project's own picture, across the whole folder
    public Bitmap[] Files = new Bitmap[0]; // otherwise its newest files, newest first. Null stands for a file without a picture.
    public string Symbol; // a Segoe Fluent Icons letter on the front, or null
}

class GlassFolderArt
{
    public const float Whole = 256; // everything below is measured on an icon this wide
    const int Small = 32; // up to this size there is only room for the folder, its colour and one sheet
    static readonly RectangleF FrontArea = new RectangleF(8, 108, 240, 126);
    static readonly Color Ink = Color.FromArgb(10, 18, 28);

    // The middle one is the newest and stands in front. Where: its centre, and how far it leans.
    static readonly float[][] Places = { new[] { 128f, 84, 0 }, new[] { 70f, 92, -8 }, new[] { 186f, 92, 8 } };

    readonly Graphics g;
    readonly GlassLook look;
    readonly float pixel; // how much of the whole one pixel is
    readonly bool small;

    GlassFolderArt(Graphics g, GlassLook look, int size)
    {
        this.g = g;
        this.look = look;
        pixel = Whole / size;
        small = size <= Small;
    }

    public static Bitmap Draw(GlassLook look, int size)
    {
        var canvas = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(canvas))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.ScaleTransform(size / Whole, size / Whole);
            new GlassFolderArt(g, look, size).Paint();
        }
        return canvas;
    }

    void Paint()
    {
        Back();
        if (look.Cover != null) Sheet(look.Cover, new RectangleF(26, 46, 204, 128), 0);
        else if (small && look.Files.Length > 0) Sheet(null, new RectangleF(34, 58, 188, 100), 0);
        else if (!small) Files();
        Front();
        if (look.Symbol != null) Symbol();
    }

    void Back()
    {
        using (var shape = BackShape())
        using (var fill = new LinearGradientBrush(new PointF(0, 20), new PointF(0, 240), Shade(.30f), Shade(.52f))) g.FillPath(fill, shape);
    }

    void Files()
    {
        for (int i = look.Files.Length - 1; i >= 0; i--)
        {
            const float Width = 92, Height = 116;
            Sheet(look.Files[i], new RectangleF(Places[i][0] - Width / 2, Places[i][1] - Height / 2, Width, Height), Places[i][2]);
        }
    }

    void Sheet(Bitmap picture, RectangleF area, float lean)
    {
        var before = g.Save();
        g.TranslateTransform(area.X + area.Width / 2, area.Y + area.Height / 2);
        g.RotateTransform(lean);
        var here = new RectangleF(-area.Width / 2, -area.Height / 2, area.Width, area.Height);
        using (var shape = Rounded(here, 12))
        using (var paper = new SolidBrush(Color.FromArgb(244, 246, 248)))
        using (var edge = new Pen(GlassColour.Faded(Ink, 90), Math.Max(2, pixel * .6f)))
        {
            g.FillPath(paper, shape);
            var inside = g.Save();
            g.SetClip(shape, CombineMode.Intersect);
            if (picture != null && IsIcon(picture)) g.DrawImage(picture, -36, -48, 72, 72);
            else if (picture != null) g.DrawImage(picture, here, Middle(picture, here.Width / here.Height), GraphicsUnit.Pixel);
            g.Restore(inside);
            g.DrawPath(edge, shape);
        }
        g.Restore(before);
    }

    void Front()
    {
        int solid = small ? 255 : 222;
        using (var shape = Rounded(FrontArea, 26))
        using (var fill = new LinearGradientBrush(new PointF(0, FrontArea.Top - 1), new PointF(0, FrontArea.Bottom + 1),
            GlassColour.Faded(GlassColour.Mixed(look.Colour, Color.White, .34f), solid), GlassColour.Faded(Shade(.10f), Math.Min(255, solid + 20))))
        {
            g.FillPath(fill, shape);
            var before = g.Save();
            g.SetClip(shape, CombineMode.Intersect);
            if (!small) Shine();
            Lip();
            g.Restore(before);
        }
    }

    // Light falling across the glass from the top left.
    void Shine()
    {
        using (var band = new GraphicsPath())
        using (var light = new LinearGradientBrush(new PointF(8, 108), new PointF(150, 234), Color.FromArgb(78, Color.White), Color.FromArgb(0, Color.White)))
        {
            band.AddPolygon(new[] { new PointF(8, 108), new PointF(150, 108), new PointF(84, 234), new PointF(8, 234) });
            g.FillPath(light, band);
        }
    }

    // The bright upper edge that makes it glass: at least one whole pixel, whatever the size.
    void Lip()
    {
        float thick = Math.Max(5, pixel);
        using (var edge = Rounded(RectangleF.Inflate(FrontArea, -thick / 2, -thick / 2), 26 - thick / 2))
        using (var light = new LinearGradientBrush(new PointF(0, FrontArea.Top - 1), new PointF(0, FrontArea.Bottom),
            Color.FromArgb(small ? 190 : 225, Color.White), Color.FromArgb(small ? 0 : 36, Color.White)))
        using (var pen = new Pen(light, thick)) g.DrawPath(pen, edge);
    }

    void Symbol()
    {
        using (var font = SymbolFont())
        using (var centred = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        using (var shape = new GraphicsPath())
        using (var shadow = new Pen(GlassColour.Faded(Shade(.55f), 90), 8) { LineJoin = LineJoin.Round })
        using (var bold = new Pen(Color.White, small ? pixel * .5f : 2) { LineJoin = LineJoin.Round })
        {
            shape.AddString(look.Symbol, font, 0, small ? 112 : 88, FrontArea, centred);
            if (!small) g.DrawPath(shadow, shape);
            g.DrawPath(bold, shape);
            g.FillPath(Brushes.White, shape);
        }
    }

    Color Shade(float dark) { return GlassColour.Mixed(look.Colour, Ink, dark); }

    static FontFamily SymbolFont()
    {
        try { return new FontFamily("Segoe Fluent Icons"); }
        catch (ArgumentException) { return new FontFamily("Segoe MDL2 Assets"); } // Windows 10, with the same letters
    }

    // The part that fills the shape: from the top of a tall picture, from the middle of a wide one.
    static RectangleF Middle(Bitmap image, float shape)
    {
        float width = Math.Min(image.Width, image.Height * shape);
        return new RectangleF((image.Width - width) / 2, 0, width, width / shape);
    }

    // An icon rather than a photo.
    public static bool IsIcon(Bitmap image)
    {
        int right = image.Width - 1, bottom = image.Height - 1;
        return new[] { image.GetPixel(0, 0), image.GetPixel(right, 0), image.GetPixel(0, bottom), image.GetPixel(right, bottom) }.Any(pixel => pixel.A < 128);
    }

    static GraphicsPath BackShape()
    {
        const float Round = 40; // twice the corner's radius
        var path = new GraphicsPath();
        path.AddArc(12, 24, Round, Round, 180, 90);
        path.AddLine(32, 24, 92, 24);
        path.AddBezier(92, 24, 108, 24, 108, 46, 124, 46);
        path.AddArc(244 - Round, 46, Round, Round, 270, 90);
        path.AddArc(244 - Round, 230 - Round, Round, Round, 0, 90);
        path.AddArc(12, 230 - Round, Round, Round, 90, 90);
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
}
