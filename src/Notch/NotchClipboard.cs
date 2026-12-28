// The last few things copied. They are kept in memory only, never written to the disk, and anything a
// password manager marks as private is left out.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

class NotchCopy
{
    public string Text; // null for a picture
    public byte[] Picture;
    public Bitmap Small;
    public DateTime When = DateTime.Now;
}

class NotchClipboard : IDisposable
{
    public const int Message = 0x31D; // Windows says that something was copied
    const int Most = 6, LongestText = 200000, Tries = 5;
    static readonly TimeSpan Settling = TimeSpan.FromMilliseconds(500);

    public readonly List<NotchCopy> Copies = new List<NotchCopy>();
    public Action Changed = delegate { };
    readonly IntPtr window;
    DateTime own = DateTime.MinValue; // when something was last copied from here
    bool gone;

    public NotchClipboard(IntPtr window)
    {
        this.window = window;
        AddClipboardFormatListener(window);
    }

    // The program that copied may still be holding the clipboard, so this asks a few times.
    public async void Look()
    {
        if (DateTime.Now - own < Settling) return; // one copy can be announced twice
        for (int i = 0; i < Tries && !gone; i++)
        {
            await Task.Delay(60 * (i + 1));
            try
            {
                if (!gone) await Take();
                return;
            }
            catch (ExternalException) { }
            catch (Exception problem)
            {
                Program.Log("clipboard " + problem.GetType().Name); // never what was in it
                return;
            }
        }
    }

    async Task Take()
    {
        var held = Clipboard.GetDataObject();
        if (held == null || IsPrivate(held)) return;
        if (held.GetDataPresent(DataFormats.UnicodeText))
        {
            var text = held.GetData(DataFormats.UnicodeText) as string;
            if (string.IsNullOrWhiteSpace(text) || text.Length > LongestText) return;
            Forget(Copies.Find(one => one.Text == text));
            Put(new NotchCopy { Text = text });
            return;
        }
        if (!held.GetDataPresent(DataFormats.Bitmap)) return;
        using (var picture = Clipboard.GetImage())
        {
            if (picture == null) return;
            var copy = new NotchCopy { Small = Shrink(picture) };
            copy.Picture = await Task.Run(() => Pack(picture));
            if (!gone) Put(copy);
        }
    }

    // Two marks that password managers use, and that Windows' own clipboard history respects.
    static bool IsPrivate(IDataObject held)
    {
        if (held.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing")) return true;
        var allowed = held.GetData("CanIncludeInClipboardHistory") as MemoryStream;
        return allowed != null && allowed.ReadByte() == 0;
    }

    void Put(NotchCopy copy)
    {
        Copies.Insert(0, copy);
        while (Copies.Count > Most) Forget(Copies[Copies.Count - 1]);
        Changed();
    }

    void Forget(NotchCopy copy)
    {
        if (copy == null) return;
        Copies.Remove(copy);
        if (copy.Small != null) copy.Small.Dispose();
    }

    static Bitmap Shrink(Image picture)
    {
        int side = Math.Min(picture.Width, picture.Height);
        var middle = new Rectangle((picture.Width - side) / 2, (picture.Height - side) / 2, side, side);
        var small = new Bitmap(96, 96);
        using (var g = Graphics.FromImage(small))
        {
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.DrawImage(picture, new Rectangle(0, 0, 96, 96), middle, GraphicsUnit.Pixel);
        }
        return small;
    }

    static byte[] Pack(Image picture)
    {
        using (var memory = new MemoryStream())
        {
            picture.Save(memory, System.Drawing.Imaging.ImageFormat.Png);
            return memory.ToArray();
        }
    }

    public void CopyAgain(NotchCopy copy)
    {
        try
        {
            own = DateTime.Now;
            if (copy.Text != null) Clipboard.SetText(copy.Text);
            else
                using (var stream = new MemoryStream(copy.Picture))
                using (var picture = Image.FromStream(stream)) Clipboard.SetImage(picture);
        }
        catch (ExternalException problem)
        {
            own = DateTime.MinValue;
            Program.Log("clipboard busy " + problem.ErrorCode);
            return;
        }
        Copies.Remove(copy);
        Copies.Insert(0, copy);
        Changed();
    }

    public void Clear()
    {
        while (Copies.Count > 0) Forget(Copies[0]);
        Changed();
    }

    public void Dispose()
    {
        gone = true;
        RemoveClipboardFormatListener(window);
        while (Copies.Count > 0) Forget(Copies[0]);
    }

    [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr window);
    [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr window);
}
