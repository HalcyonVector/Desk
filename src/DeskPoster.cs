// The picture behind the page. A copy of it is kept as a ready-made bitmap, so the next start can show it at once
// (see FirstPicture). When the wallpaper changes by itself, that copy is already the picture the next start will use.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;

partial class DeskForm
{
    const string OwnPictures = "own-picture"; // the photos you added, as files, because Windows can't read them from the page
    static readonly string ownFolder = Path.Combine(Program.Data, OwnPictures);
    readonly string posterFile = Path.Combine(Program.Data, "poster.txt"); // the picture the next start opens with
    Bitmap poster;
    string shown; // the picture on the desktop now

    string WallpaperName() { return shown ?? NextStart(); }
    string NextStart() { return File.Exists(posterFile) ? File.ReadAllText(posterFile).Trim() : "assets/wallpaper-dusk.jpg"; }

    void LoadPoster()
    {
        try
        {
            if (poster != null && poster.Size == Size) return;
            if (shown == null && LoadReadyPoster()) return;
            var next = Draw(WallpaperName());
            if (next == null) return;
            if (poster != null) poster.Dispose();
            poster = next;
            SaveForNextStart();
        }
        catch (Exception x) { Program.Log("poster " + x.Message); }
    }

    // The page says which picture it shows, and which one the next start should open with.
    void TakePoster(Dictionary<string, object> value)
    {
        string now = value["now"] as string ?? "", next = value["next"] as string ?? now;
        if (PictureFile(now) == null || PictureFile(next) == null) return;
        bool newPicture = now != WallpaperName(), newStart = next != NextStart();
        shown = now;
        if (newPicture)
        {
            var drawn = Draw(now);
            if (poster != null) poster.Dispose();
            poster = drawn;
            Invalidate();
            if (dock != null) dock.TakeColour(poster);
            if (notch != null) notch.TakeColour(poster);
        }
        if (!newStart) return;
        File.WriteAllText(posterFile, next);
        SaveForNextStart();
        WindowsWallpaper.Match();
    }

    void SaveForNextStart()
    {
        var name = NextStart();
        if (name == WallpaperName()) { poster.Save(FirstPicture.FileIn(Program.Data), ImageFormat.Bmp); return; }
        using (var drawn = Draw(name))
            if (drawn != null) drawn.Save(FirstPicture.FileIn(Program.Data), ImageFormat.Bmp);
    }

    Bitmap Draw(string name)
    {
        var file = PictureFile(name);
        if (file == null) return null;
        using (var src = Image.FromFile(file))
        {
            var drawn = new Bitmap(Width, Height, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(drawn))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                float s = Math.Max((float)Width / src.Width, (float)Height / src.Height);
                float w = src.Width * s, h = src.Height * s;
                g.DrawImage(src, (Width - w) * .5f, (Height - h) * .42f, w, h); // same crop as .wall in styles.css
            }
            return drawn;
        }
    }

    string PictureFile(string name) { return name.EndsWith(".jpg") ? LocalFile("/" + name) : null; }

    // The copy made last time, if the picture and the screen are still the same.
    bool LoadReadyPoster()
    {
        var made = FirstPicture.FileIn(Program.Data);
        try
        {
            if (!File.Exists(made) || File.Exists(posterFile) && File.GetLastWriteTimeUtc(posterFile) > File.GetLastWriteTimeUtc(made)) return false;
            using (var src = Image.FromFile(made))
            {
                if (src.Width != Width || src.Height != Height) return false;
                if (poster != null) poster.Dispose();
                poster = new Bitmap(src);
            }
            return true;
        }
        catch (Exception) { return false; } // damaged: make it again
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (poster == null) base.OnPaintBackground(e);
        else e.Graphics.DrawImage(poster, ClientRectangle);
    }

    /* ---------- the photos you added ---------- */

    static string OwnFile(object id)
    {
        var name = id as string ?? "";
        return Regex.IsMatch(name, @"^[\w-]{1,60}$") ? Path.Combine(ownFolder, name + ".jpg") : null;
    }

    static bool HasOwn(object id)
    {
        var file = OwnFile(id);
        return file != null && File.Exists(file);
    }

    static void KeepOwn(Dictionary<string, object> value)
    {
        var file = OwnFile(value["id"]);
        if (file == null) return;
        Directory.CreateDirectory(ownFolder);
        File.WriteAllBytes(file, Convert.FromBase64String((string)value["jpeg"]));
    }

    // One photo was deleted in Settings, or all of them ("*") by Reset everything.
    static void ForgetOwn(object id)
    {
        if (id as string == "*") { if (Directory.Exists(ownFolder)) Directory.Delete(ownFolder, true); }
        else if (HasOwn(id)) File.Delete(OwnFile(id));
    }
}
