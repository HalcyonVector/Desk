// Makes a folder's glass icon and writes it as a Windows icon.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

static class GlassFolderIcon
{
    static readonly int[] Sizes = { 16, 20, 24, 32, 40, 48, 64, 96, 128, 256 };

    public static string Place { get { return Path.Combine(Program.Data, "folder-icons"); } }

    // cover: the picture that stands for a project, or null. files: its newest ones, as PNG files, newest first.
    public static string Draw(string folder, byte[] cover, byte[][] files)
    {
        Directory.CreateDirectory(Place);
        // A new name each time, because Windows remembers icons by their name.
        string file = Path.Combine(Place, Guid.NewGuid().ToString("N") + ".ico");
        var own = GlassPlaces.MarkOf(folder);
        var look = new GlassLook { Cover = Open(cover), Files = files.Select(Open).ToArray(), Symbol = own != null ? own.Symbol : null };
        try
        {
            var photo = look.Cover ?? look.Files.FirstOrDefault(image => image != null && !GlassFolderArt.IsIcon(image));
            look.Colour = own != null ? own.Colour : GlassColour.Of(photo, Path.GetFileName(folder));
            File.WriteAllBytes(file, Pack(Sizes.Select(size => Png(look, size)).ToArray()));
        }
        finally
        {
            foreach (var image in look.Files.Concat(new[] { look.Cover })) if (image != null) image.Dispose();
        }
        return file;
    }

    // File Explorer itself on the dock, in its own yellow and blue, with room around it like the other apps' logos.
    static readonly Lazy<Bitmap> explorer = new Lazy<Bitmap>(delegate
    {
        const int Side = 256, Room = 20;
        var tile = new Bitmap(Side, Side, PixelFormat.Format32bppArgb);
        using (var sheet = new Bitmap(204, 128))
        using (var paint = Graphics.FromImage(sheet))
        {
            paint.Clear(Color.FromArgb(52, 148, 240));
            var look = new GlassLook { Colour = Color.FromArgb(255, 184, 28), Cover = sheet };
            using (var folder = GlassFolderArt.Draw(look, Side - Room * 2))
            using (var g = Graphics.FromImage(tile)) g.DrawImage(folder, Room, Room, folder.Width, folder.Height);
        }
        return tile;
    });
    public static Bitmap Explorer { get { return explorer.Value; } }

    static Bitmap Open(byte[] png)
    {
        if (png == null) return null;
        using (var stream = new MemoryStream(png))
        using (var image = Image.FromStream(stream)) return new Bitmap(image);
    }

    static byte[] Png(GlassLook look, int size)
    {
        using (var icon = GlassFolderArt.Draw(look, size))
        using (var stream = new MemoryStream())
        {
            icon.Save(stream, ImageFormat.Png);
            return stream.ToArray();
        }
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
