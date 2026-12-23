// Reads the words in a picture of a timetable with the text reader built into Windows, on this laptop.
// For each word it also finds the box around it, so the page can tell which cell, day and hour it belongs to.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Windows.Foundation;
using Point = System.Drawing.Point;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

static class TimetableReader
{
    static byte[] gray;
    static int W, H;

    // from: "file" asks for a picture, "clipboard" takes a screenshot that was copied. Null when nothing was chosen.
    public static async Task<object> Read(string from, IWin32Window owner)
    {
        try
        {
            using (var picked = from == "clipboard" ? Pasted() : Chosen(owner))
            {
                if (picked == null) return new Dictionary<string, object> { { "none", from } };
                return await Words(picked);
            }
        }
        catch (Exception x) { Program.Log("timetable: " + x.Message); return new Dictionary<string, object> { { "error", "That picture could not be opened" } }; }
        finally { gray = null; }
    }

    public static async Task<object> Words(Image picked)
    {
        using (var big = Sized(picked))
        {
            var engine = OcrEngine.TryCreateFromUserProfileLanguages() ?? OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language("en-US"));
            if (engine == null) return new Dictionary<string, object> { { "error", "Windows has no text reader for your language" } };
            Measure(big);
            var words = (await See(engine, big)).Lines.SelectMany(l => l.Words).Select(w => new Word(w)).ToList();
            // The reader skips short words and misreads small digits on a full page, and its mistakes change with the size
            // of the letters. So every cell is read again on its own in several sizes, and the page takes the majority.
            double k = (double)W / picked.Width, tall = words.Count == 0 ? 0 : words.Select(w => w.Tall / k).OrderBy(h => h).ElementAt(words.Count / 2);
            var cells = new List<object>();
            if (tall > 0) foreach (var c in Cells(words))
            {
                var read = new List<object>();
                foreach (var way in new[] { 10, 12, 15, -15, 20, 25, -50 })
                    using (var part = Closer(picked, c, k, Math.Abs(way) / (tall * 0.8), way < 0)) read.Add((await See(engine, part)).Lines.Select(l => l.Text).ToList());
                cells.Add(new Dictionary<string, object> { { "l", c.Left }, { "u", c.Top }, { "r", c.Right }, { "d", c.Bottom }, { "read", read } });
            }
            return new Dictionary<string, object> { { "w", W }, { "h", H }, { "words", words.Select(w => w.Plain()).ToList() }, { "cells", cells }, { "picture", Preview(big) } };
        }
    }

    static Task<T> Wait<T>(IAsyncOperation<T> work)
    {
        var done = new TaskCompletionSource<T>();
        work.Completed = delegate(IAsyncOperation<T> w, AsyncStatus s) { if (s == AsyncStatus.Completed) done.TrySetResult(w.GetResults()); else done.TrySetException(w.ErrorCode ?? new OperationCanceledException()); };
        return done.Task;
    }

    static Image Pasted() { return Clipboard.ContainsImage() ? Clipboard.GetImage() : null; }

    static Image Chosen(IWin32Window owner)
    {
        using (var d = new OpenFileDialog { Title = "Choose a picture of your timetable", Filter = "Pictures|*.jpg;*.jpeg;*.png;*.bmp", CheckFileExists = true })
            return d.ShowDialog(owner) == DialogResult.OK ? Image.FromStream(new MemoryStream(File.ReadAllBytes(d.FileName))) : null;
    }

    // Upright, and large enough for small print to be read.
    static Bitmap Sized(Image img)
    {
        if (img.PropertyIdList.Contains(0x112))
        {
            int turn = BitConverter.ToUInt16(img.GetPropertyItem(0x112).Value, 0);
            if (turn == 3) img.RotateFlip(RotateFlipType.Rotate180FlipNone); else if (turn == 6) img.RotateFlip(RotateFlipType.Rotate90FlipNone); else if (turn == 8) img.RotateFlip(RotateFlipType.Rotate270FlipNone);
        }
        double k = Math.Min(3, 2800.0 / Math.Max(img.Width, img.Height));
        W = Math.Max(1, (int)(img.Width * k)); H = Math.Max(1, (int)(img.Height * k));
        var to = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(to)) { g.Clear(Color.White); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(img, 0, 0, W, H); }
        return to;
    }

    static byte[] Bytes(Bitmap b)
    {
        var data = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var all = new byte[b.Width * b.Height * 4];
        Marshal.Copy(data.Scan0, all, 0, all.Length);
        b.UnlockBits(data);
        return all;
    }

    static void Measure(Bitmap b)
    {
        var all = Bytes(b);
        gray = new byte[W * H];
        for (int i = 0; i < gray.Length; i++) gray[i] = (byte)((all[i * 4] * 29 + all[i * 4 + 1] * 150 + all[i * 4 + 2] * 77) >> 8);
    }

    static async Task<OcrResult> See(OcrEngine engine, Bitmap b)
    {
        var writer = new Windows.Storage.Streams.DataWriter();
        writer.WriteBytes(Bytes(b));
        using (var soft = SoftwareBitmap.CreateCopyFromBuffer(writer.DetachBuffer(), BitmapPixelFormat.Bgra8, b.Width, b.Height)) return await Wait(engine.RecognizeAsync(soft));
    }

    // One cell of the picture as it came, without its lines, on a margin of its own background.
    static Bitmap Closer(Image from, Rectangle c, double k, double scale, bool sharp)
    {
        var part = new RectangleF((float)((c.X + 6) / k), (float)((c.Y + 6) / k), (float)((c.Width - 12) / k), (float)((c.Height - 12) / k));
        int w = Math.Max(20, (int)(part.Width * scale)), h = Math.Max(20, (int)(part.Height * scale)), edge = 20 + (int)(10 * scale);
        int back = gray[Math.Min(H - 1, c.Y + 9) * W + Math.Min(W - 1, c.X + 9)];
        var to = new Bitmap(w + edge * 2, h + edge * 2, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(to))
        {
            g.Clear(Color.FromArgb(back, back, back));
            g.InterpolationMode = sharp ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
            g.DrawImage(from, new RectangleF(edge, edge, w, h), part, GraphicsUnit.Pixel);
        }
        return to;
    }

    // The ruled cells: those around the words that were found, and those where a row and a column cross.
    static List<Rectangle> Cells(List<Word> words)
    {
        var cells = new List<Rectangle>();
        foreach (var c in words.Select(w => w.Cell))
        {
            if (c.Width < 40 || c.Height < 30 || c.Width > W * 0.7 || c.Height > H * 0.5) continue;
            if (!cells.Any(o => Same(o, c))) cells.Add(c);
        }
        if (cells.Count < 6) return new List<Rectangle>();
        var columns = Bands(cells.Select(c => new Point(c.Left, c.Right)));
        var rows = Bands(cells.Select(c => new Point(c.Top, c.Bottom)));
        foreach (var x in columns) foreach (var y in rows)
        {
            var c = Rectangle.FromLTRB(x.X, y.X, x.Y, y.Y);
            var mid = new Point(c.X + c.Width / 2, c.Y + c.Height / 2);
            if (cells.Count < 150 && !cells.Any(o => o.Contains(mid) || c.Contains(new Point(o.X + o.Width / 2, o.Y + o.Height / 2))) && HasInk(c)) cells.Add(c);
        }
        return cells.Count > 150 ? new List<Rectangle>() : cells;
    }

    static bool Same(Rectangle a, Rectangle b) { return Math.Abs(a.Left - b.Left) + Math.Abs(a.Right - b.Right) + Math.Abs(a.Top - b.Top) + Math.Abs(a.Bottom - b.Bottom) < 60; }

    // The single rows or columns: a stretch that has no smaller one inside it.
    static List<Point> Bands(IEnumerable<Point> all)
    {
        var kept = new List<Point>();
        foreach (var p in all.OrderBy(p => p.Y - p.X)) if (!kept.Any(k => { int m = (k.X + k.Y) / 2, n = (p.X + p.Y) / 2; return (m > p.X && m < p.Y) || (n > k.X && n < k.Y); })) kept.Add(p);
        return kept;
    }

    static bool HasInk(Rectangle c)
    {
        int low = 255, high = 0;
        for (int y = c.Top + 10; y < c.Bottom - 10; y += 3) for (int x = c.Left + 10; x < c.Right - 10; x += 3) { var g = gray[y * W + x]; if (g < low) low = g; if (g > high) high = g; }
        return high - low > 50;
    }

    // Is there a straight edge here, a ruled line or a change of fill, along nearly the whole stretch?
    static bool Edge(int at, int from, int to, bool upright)
    {
        from = Math.Max(0, from); to = Math.Min((upright ? H : W) - 1, to);
        int max = (upright ? W : H) - 5, up = 0, down = 0, n = 0;
        if (at < 0 || at > max) return false;
        for (int i = from; i <= to; i += 2, n++)
        {
            int a = upright ? gray[i * W + at] : gray[at * W + i], b = upright ? gray[i * W + at + 4] : gray[(at + 4) * W + i];
            if (b - a > 12) up++; else if (a - b > 12) down++;
        }
        return n > 3 && Math.Max(up, down) >= n * 0.9;
    }

    // A word, and L, U, R, D: the edges around it, or -1 where there is none before the end of the picture.
    class Word
    {
        readonly string Text;
        readonly int x, y, w, h;
        int L = -1, U = -1, R = -1, D = -1;

        public Word(OcrWord q)
        {
            var b = q.BoundingRect; Text = q.Text; x = (int)b.X; y = (int)b.Y; w = (int)b.Width; h = (int)b.Height;
            int more = Math.Max(4, h / 3);
            for (int i = x - 6; i >= 0; i--) if (Edge(i, y - more, y + h + more, true)) { L = i; break; }
            for (int i = x + w + 2; i < W; i++) if (Edge(i, y - more, y + h + more, true)) { R = i; break; }
            for (int i = y - 6; i >= 0; i--) if (Edge(i, x - more, x + w + more, false)) { U = i; break; }
            for (int i = y + h + 2; i < H; i++) if (Edge(i, x - more, x + w + more, false)) { D = i; break; }
        }

        public int Tall { get { return h; } }
        // The cell around the word, or nothing where the lines do not close.
        public Rectangle Cell { get { return L < 0 || U < 0 || R < 0 || D < 0 ? Rectangle.Empty : Rectangle.FromLTRB(L, U, R, D); } }
        public object Plain() { return new Dictionary<string, object> { { "t", Text }, { "x", x }, { "y", y }, { "w", w }, { "h", h }, { "l", L }, { "u", U }, { "r", R }, { "d", D } }; }
    }

    static string Preview(Bitmap b)
    {
        double k = Math.Min(1, 1400.0 / Math.Max(W, H));
        using (var small = new Bitmap(b, Math.Max(1, (int)(W * k)), Math.Max(1, (int)(H * k))))
        using (var to = new MemoryStream()) { small.Save(to, ImageFormat.Jpeg); return "data:image/jpeg;base64," + Convert.ToBase64String(to.ToArray()); }
    }
}
