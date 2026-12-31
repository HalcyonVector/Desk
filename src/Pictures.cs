// Pictures from folders on this laptop, for the Photos widget. Only folders you picked in the
// Windows folder window can be read, and pictures are shrunk to the widget's size first.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

static class Pictures
{
    const int Most = 5000;
    static readonly string file = Path.Combine(Program.Data, "picture-folders.txt");
    static readonly string[] kinds = { ".jpg", ".jpeg", ".png", ".bmp" };
    static readonly SemaphoreSlim turn = new SemaphoreSlim(1); // one large picture in memory at a time
    static int choosing;

    static string[] Folders() { return File.Exists(file) ? File.ReadAllLines(file) : new string[0]; }

    static bool Picked(string path)
    {
        var full = Path.GetFullPath(path).TrimEnd('\\') + "\\";
        return Folders().Any(f => full.StartsWith(f.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase));
    }

    // Every picture in a folder and the folders inside it.
    public static string[] List(string folder)
    {
        if (!Picked(folder)) throw new UnauthorizedAccessException("folder was not picked");
        if (!Directory.Exists(folder)) throw new DirectoryNotFoundException("picture folder is missing");
        var found = new List<string>();
        var todo = new Queue<DirectoryInfo>();
        todo.Enqueue(new DirectoryInfo(folder));
        while (todo.Count > 0 && found.Count < Most)
        {
            FileSystemInfo[] all;
            try { all = todo.Dequeue().GetFileSystemInfos(); }
            catch (UnauthorizedAccessException) { continue; }
            catch (IOException) { continue; }
            foreach (var i in all)
            {
                if ((i.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                var d = i as DirectoryInfo;
                if (d != null) { if ((i.Attributes & FileAttributes.ReparsePoint) == 0 || ((int)i.Attributes & 0x400000) != 0 || Cloud(d)) todo.Enqueue(d); continue; }
                // Online-only OneDrive files would have to be downloaded, so leave them.
                if (((int)i.Attributes & (0x400000 | 0x1000)) != 0) continue;
                if (kinds.Contains(i.Extension.ToLowerInvariant()) && found.Count < Most) found.Add(i.FullName);
            }
        }
        return found.ToArray();
    }

    static bool Cloud(DirectoryInfo d)
    {
        var one = Environment.GetEnvironmentVariable("OneDrive");
        return !string.IsNullOrEmpty(one) && d.FullName.StartsWith(one + "\\", StringComparison.OrdinalIgnoreCase);
    }

    public static async Task<byte[]> Read(string path, int w, int h)
    {
        if (!Picked(path) || !kinds.Contains(Path.GetExtension(path).ToLowerInvariant())) throw new UnauthorizedAccessException("picture is not in a picked folder");
        w = Math.Max(64, Math.Min(1600, w)); h = Math.Max(64, Math.Min(1600, h));
        await turn.WaitAsync();
        try { return await Task.Run(delegate { return Shrink(path, w, h); }); }
        finally { turn.Release(); }
    }

    static byte[] Shrink(string path, int w, int h)
    {
        using (var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var img = Image.FromStream(s, false, false))
        {
            if (img.PropertyIdList.Contains(0x112)) // which way up the camera was
            {
                int turn = img.GetPropertyItem(0x112).Value[0];
                var flips = new[] { RotateFlipType.RotateNoneFlipNone, RotateFlipType.RotateNoneFlipNone, RotateFlipType.RotateNoneFlipX, RotateFlipType.Rotate180FlipNone, RotateFlipType.Rotate180FlipX,
                    RotateFlipType.Rotate90FlipX, RotateFlipType.Rotate90FlipNone, RotateFlipType.Rotate270FlipX, RotateFlipType.Rotate270FlipNone };
                if (turn > 1 && turn < 9) img.RotateFlip(flips[turn]);
            }
            // The whole picture, as large as fits in the widget and never enlarged.
            float k = Math.Min(1f, Math.Min(w / (float)img.Width, h / (float)img.Height));
            w = Math.Max(1, (int)Math.Round(img.Width * k)); h = Math.Max(1, (int)Math.Round(img.Height * k));
            using (var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb))
            using (var g = Graphics.FromImage(bmp))
            using (var edge = new ImageAttributes())
            using (var m = new MemoryStream())
            using (var quality = new EncoderParameters(1))
            {
                edge.SetWrapMode(WrapMode.TileFlipXY);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(img, new Rectangle(0, 0, w, h), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, edge);
                quality.Param[0] = new EncoderParameter(Encoder.Quality, 88L);
                bmp.Save(m, ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid), quality);
                return m.ToArray();
            }
        }
    }

    // The Windows folder window. For pictures it allows several folders and remembers them; otherwise it picks one.
    public static Task<string[]> Choose(bool one = false, string title = "Choose the folder for this class")
    {
        if (Interlocked.Exchange(ref choosing, 1) == 1) return Task.FromResult(new string[0]);
        var t = new TaskCompletionSource<string[]>();
        var th = new Thread((ThreadStart)delegate
        {
            try
            {
                var got = Ask(one, title);
                if (!one) File.WriteAllLines(file, Folders().Concat(got).Distinct(StringComparer.OrdinalIgnoreCase));
                t.SetResult(got);
            }
            catch (Exception x) { t.SetException(x); }
            finally { choosing = 0; }
        });
        th.SetApartmentState(ApartmentState.STA);
        th.IsBackground = true;
        th.Start();
        return t.Task;
    }

    static string[] Ask(bool one, string title)
    {
        var d = (IFileOpenDialog)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")));
        try
        {
            uint o;
            d.GetOptions(out o);
            d.SetOptions(o | 0x20 | (one ? 0u : 0x200u) | 0x40 | 0x800); // folders, several, on this laptop, must exist
            d.SetTitle(one ? title : "Choose picture folders (hold Ctrl for several)");
            d.SetOkButtonLabel(one ? "Use folder" : "Use folders");
            // Desk sits below every other window, so bring this one to the front once it is open.
            using (var soon = new System.Windows.Forms.Timer { Interval = 50 })
            {
                soon.Tick += delegate
                {
                    IntPtr h;
                    ((IOleWindow)d).GetWindow(out h);
                    if (h == IntPtr.Zero || !IsWindowVisible(h)) return;
                    soon.Stop();
                    SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, 3);
                    SetForegroundWindow(h);
                };
                soon.Start();
                if (d.Show(IntPtr.Zero) != 0) return new string[0];
            }
            IShellItemArray items;
            d.GetResults(out items);
            uint n;
            items.GetCount(out n);
            var got = new List<string>();
            for (uint i = 0; i < n; i++)
            {
                IShellItem it; IntPtr p;
                items.GetItemAt(i, out it);
                it.GetDisplayName(0x80058000, out p); // its path
                got.Add(Marshal.PtrToStringUni(p));
                Marshal.FreeCoTaskMem(p);
            }
            return got.ToArray();
        }
        finally { Marshal.ReleaseComObject(d); }
    }

    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);

    [ComImport, Guid("00000114-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IOleWindow { [PreserveSig] int GetWindow(out IntPtr h); }
    [ComImport, Guid("d57c7288-d4ad-4768-be02-9d969532d960"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileOpenDialog
    {
        [PreserveSig] int Show(IntPtr owner);
        void SetFileTypes(uint n, IntPtr types); void SetFileTypeIndex(uint i); void GetFileTypeIndex(out uint i);
        void Advise(IntPtr e, out uint c); void Unadvise(uint c);
        void SetOptions(uint o); void GetOptions(out uint o);
        void SetDefaultFolder(IntPtr i); void SetFolder(IntPtr i); void GetFolder(out IntPtr i); void GetCurrentSelection(out IntPtr i);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string s); void GetFileName(out IntPtr s);
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string s); void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string s); void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string s);
        void GetResult(out IntPtr i); void AddPlace(IntPtr i, int f); void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string s);
        void Close(int hr); void SetClientGuid(ref Guid g); void ClearClientData(); void SetFilter(IntPtr f);
        void GetResults(out IShellItemArray items); void GetSelectedItems(out IShellItemArray items);
    }
    [ComImport, Guid("b63ea76d-1f85-456f-a19c-48159efa858b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemArray
    {
        void BindToHandler(IntPtr a, IntPtr b, IntPtr c, out IntPtr d); void GetPropertyStore(int f, IntPtr r, out IntPtr p); void GetPropertyDescriptionList(IntPtr k, IntPtr r, out IntPtr p);
        void GetAttributes(int f, uint m, out uint a); void GetCount(out uint n); void GetItemAt(uint i, out IShellItem it);
    }
    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem
    {
        void BindToHandler(IntPtr a, IntPtr b, IntPtr c, out IntPtr d); void GetParent(out IShellItem p); void GetDisplayName(uint kind, out IntPtr name);
    }
}
