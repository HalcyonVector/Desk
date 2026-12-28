// The light in the open notch: a dimmed view of the wallpaper, or of the cover of what is playing.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

// A picture that fills the notch behind everything else.
class NotchScene : IDisposable
{
    readonly Bitmap picture;
    readonly TextureBrush whole;

    public NotchScene(Bitmap picture)
    {
        this.picture = picture;
        whole = new TextureBrush(picture, WrapMode.Clamp); // any other way of filling is fifty times slower
    }

    public int Height { get { return picture.Height; } }

    public void Paint(Graphics canvas, GraphicsPath shape, float left, float top, float strength)
    {
        if (strength <= 0) return;
        if (strength >= 1)
        {
            Fill(canvas, whole, shape, left, top);
            return;
        }
        using (var look = new ImageAttributes())
        {
            look.SetColorMatrix(new ColorMatrix { Matrix33 = strength });
            look.SetWrapMode(WrapMode.Clamp);
            var all = new Rectangle(0, 0, picture.Width, picture.Height);
            using (var faded = new TextureBrush(picture, all, look)) Fill(canvas, faded, shape, left, top);
        }
    }

    static void Fill(Graphics canvas, TextureBrush brush, GraphicsPath shape, float left, float top)
    {
        brush.ResetTransform();
        brush.TranslateTransform((float)Math.Round(left), (float)Math.Round(top)); // whole pixels, or it is drawn slowly
        var before = canvas.Save(); // the picture already has its size, so nothing needs to be worked out again
        canvas.InterpolationMode = InterpolationMode.NearestNeighbor;
        canvas.PixelOffsetMode = PixelOffsetMode.None;
        canvas.FillPath(brush, shape);
        canvas.Restore(before);
    }

    public void Dispose()
    {
        whole.Dispose();
        picture.Dispose();
    }
}

class NotchLight : IDisposable
{
    public const float CoverSize = 216; // the cover fills the left side of the notch
    const float Beside = 24; // the notch swings a little past its size
    const int WallpaperDark = 192, CoverDark = 182; // of 255: white words stay readable on any picture

    readonly Size size;
    readonly float scale;
    NotchScene wallpaper, cover;
    Bitmap coverFrom;

    public Bitmap Desktop; // the wallpaper, small

    public NotchLight(float scale)
    {
        this.scale = scale;
        size = new Size((int)((NotchPage.Width + 2 * Beside) * scale), (int)(NotchPages.Tallest * scale));
    }

    public void TakeWallpaper(Image picture)
    {
        ForgetWallpaper();
        Desktop = Cropped(picture, new Size(384, 216));
        wallpaper = new NotchScene(Softened(Desktop, 5, WallpaperDark));
    }

    // Seen through the notch's lower edge, so the land stays in view however tall the tab is.
    public void PaintWallpaper(Graphics canvas, GraphicsPath shape, float left, float height, float strength)
    {
        if (wallpaper != null) wallpaper.Paint(canvas, shape, left - Beside * scale, height - wallpaper.Height, strength);
    }

    public void PaintCover(Graphics canvas, GraphicsPath shape, float left, NotchTrack track, float strength)
    {
        if (strength <= 0 || track == null || track.Cover == null) return;
        if (track.Cover != coverFrom)
        {
            if (cover != null) cover.Dispose();
            cover = new NotchScene(CoverScene(track));
            coverFrom = track.Cover;
        }
        cover.Paint(canvas, shape, left - Beside * scale, 0, strength);
    }

    Bitmap CoverScene(NotchTrack track)
    {
        Bitmap scene;
        using (var solid = OnItsColour(track)) scene = Softened(solid, 32, CoverDark);
        using (var canvas = Graphics.FromImage(scene))
        {
            canvas.InterpolationMode = InterpolationMode.HighQualityBicubic;
            canvas.PixelOffsetMode = PixelOffsetMode.HighQuality;
            canvas.TranslateTransform((int)(Beside * scale), 0);
            if (track.IsIcon) // an app's icon has clear edges of its own
            {
                canvas.DrawImage(track.Cover, 56 * scale, 74 * scale, 104 * scale, 104 * scale);
                return scene;
            }
            int side = (int)(CoverSize * scale);
            using (var sharp = Cropped(track.Cover, new Size(side, side)))
            {
                FadeOut(sharp);
                canvas.DrawImageUnscaled(sharp, 0, 0);
            }
        }
        return scene;
    }

    // Icons have clear parts, which would turn into dark holes in the light.
    static Bitmap OnItsColour(NotchTrack track)
    {
        var solid = new Bitmap(96, 96, PixelFormat.Format32bppPArgb);
        using (var canvas = Graphics.FromImage(solid))
        {
            canvas.Clear(track.Colour);
            canvas.InterpolationMode = InterpolationMode.HighQualityBicubic;
            canvas.DrawImage(track.Cover, 0, 0, 96, 96);
        }
        return solid;
    }

    // Blurred by making it tiny and large again, and then darkened.
    Bitmap Softened(Image picture, int coarse, int dark)
    {
        using (var tiny = Cropped(picture, new Size(size.Width / coarse, size.Height / coarse)))
        {
            var soft = Cropped(tiny, size);
            using (var canvas = Graphics.FromImage(soft))
            using (var ink = new SolidBrush(Color.FromArgb(dark, 6, 8, 12)))
                canvas.FillRectangle(ink, 0, 0, size.Width, size.Height);
            return soft;
        }
    }

    // The middle of the picture, in another size.
    static Bitmap Cropped(Image picture, Size size)
    {
        var result = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
        float zoom = Math.Max((float)size.Width / picture.Width, (float)size.Height / picture.Height);
        float width = size.Width / zoom, height = size.Height / zoom;
        var from = new RectangleF((picture.Width - width) / 2, (picture.Height - height) / 2, width, height);
        using (var canvas = Graphics.FromImage(result))
        using (var edges = new ImageAttributes())
        {
            canvas.InterpolationMode = InterpolationMode.HighQualityBicubic;
            canvas.PixelOffsetMode = PixelOffsetMode.HighQuality;
            edges.SetWrapMode(WrapMode.TileFlipXY); // or the edges would mix with nothing and turn dark
            var to = new Rectangle(Point.Empty, size);
            canvas.DrawImage(picture, to, from.X, from.Y, from.Width, from.Height, GraphicsUnit.Pixel, edges);
        }
        return result;
    }

    // Clear towards the right and at the bottom. Colours are stored multiplied, so all four parts shrink alike.
    static void FadeOut(Bitmap picture)
    {
        var all = new Rectangle(0, 0, picture.Width, picture.Height);
        var data = picture.LockBits(all, ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
        var bytes = new byte[data.Stride * data.Height];
        System.Runtime.InteropServices.Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
        for (int y = 0; y < data.Height; y++)
        {
            float down = Ease(1 - (float)y / data.Height, .3f);
            for (int x = 0; x < data.Width; x++)
            {
                float keep = down * Ease(1 - (float)x / data.Width, .5f);
                int at = y * data.Stride + x * 4;
                for (int part = 0; part < 4; part++) bytes[at + part] = (byte)(bytes[at + part] * keep);
            }
        }
        System.Runtime.InteropServices.Marshal.Copy(bytes, 0, data.Scan0, bytes.Length);
        picture.UnlockBits(data);
    }

    static float Ease(float left, float over)
    {
        float share = Math.Min(1, left / over);
        return share * share * (3 - 2 * share);
    }

    void ForgetWallpaper()
    {
        if (wallpaper != null) wallpaper.Dispose();
        if (Desktop != null) Desktop.Dispose();
        wallpaper = null;
        Desktop = null;
    }

    public void Dispose()
    {
        ForgetWallpaper();
        if (cover != null) cover.Dispose();
    }

    /* ---------- colours ---------- */

    public static Color Mix(Color one, Color other, float share)
    {
        return Color.FromArgb(
            (int)(one.R + (other.R - one.R) * share),
            (int)(one.G + (other.G - one.G) * share),
            (int)(one.B + (other.B - one.B) * share));
    }

    // The colour a picture is remembered by, made light enough to stand out on dark.
    public static Color ColourOf(Bitmap picture)
    {
        double red = 0, green = 0, blue = 0, all = 0;
        using (var small = Cropped(picture, new Size(16, 16)))
            for (int i = 0; i < 256; i++)
            {
                var one = small.GetPixel(i % 16, i / 16);
                double weight = Math.Pow(one.GetSaturation(), 2) * one.GetBrightness() * one.A / 255 + .0001;
                red += one.R * weight;
                green += one.G * weight;
                blue += one.B * weight;
                all += weight;
            }
        var colour = Color.FromArgb((int)(red / all), (int)(green / all), (int)(blue / all));
        while (Luminance(colour) < 150) colour = Mix(colour, Color.White, .12f);
        return colour;
    }

    static double Luminance(Color colour) { return .3 * colour.R + .59 * colour.G + .11 * colour.B; }
}
