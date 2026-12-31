// Optional: keeps the Windows wallpaper the same as Desk's picture, so nothing else flashes up at sign-in.
// The wallpaper you had is remembered, and comes back when Desk or this option is turned off.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

static class WindowsWallpaper
{
    static readonly object turn = new object(); // one change at a time
    static string Folder { get { return Path.Combine(Program.Data, "matching"); } } // our copies
    static string BeforeFile { get { return Path.Combine(Program.Data, "wallpaper-before.txt"); } }
    static string OnFile { get { return Path.Combine(Program.Data, "match.txt"); } }

    public static bool On { get { return File.Exists(OnFile); } }

    public static void Turn(bool on)
    {
        if (on) { File.WriteAllText(OnFile, "on"); Match(); }
        else { File.Delete(OnFile); Restore(); }
    }

    public static void Match() { if (On) InBackground(MatchNow); }
    public static void Restore() { InBackground(RestoreNow); }

    static void InBackground(Action work)
    {
        var t = new Thread(delegate() { lock (turn) try { work(); } catch (Exception x) { Program.Log("windows wallpaper " + x.Message); } });
        t.SetApartmentState(ApartmentState.STA);
        t.Start(); // not a background thread: leaving Desk still finishes putting the old wallpaper back
    }

    static void MatchNow()
    {
        string made = FirstPicture.FileIn(Program.Data), nameFile = Path.Combine(Program.Data, "poster.txt");
        if (!On || !File.Exists(made)) return;
        var name = File.Exists(nameFile) ? Path.GetFileNameWithoutExtension(File.ReadAllText(nameFile).Trim()) : "first";
        var api = (IDesktopWallpaper)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")));
        var now = api.GetWallpaper(null) ?? "";
        string file;
        using (var src = Image.FromFile(made))
        {
            file = Path.Combine(Folder, name + "-" + src.Width + "x" + src.Height + ".jpg");
            if (string.Equals(now, file, StringComparison.OrdinalIgnoreCase) && File.Exists(file)) return;
            Directory.CreateDirectory(Folder);
            var codec = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
            using (var how = new EncoderParameters(1))
            {
                how.Param[0] = new EncoderParameter(Encoder.Quality, 95L);
                src.Save(file, codec, how);
            }
        }
        if (!Ours(now)) File.WriteAllLines(BeforeFile, new[] { now, api.GetPosition().ToString() });
        api.SetWallpaper(null, file);
        api.SetPosition(4); // fill
        foreach (var old in Directory.GetFiles(Folder, "*.jpg").Where(f => !string.Equals(f, file, StringComparison.OrdinalIgnoreCase)))
            try { File.Delete(old); } catch (IOException) { } // still being read: next time
    }

    static void RestoreNow()
    {
        if (!File.Exists(BeforeFile)) return;
        var before = File.ReadAllLines(BeforeFile);
        var api = (IDesktopWallpaper)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")));
        if (!Ours(api.GetWallpaper(null) ?? "")) return; // you picked another one since: leave it
        if (before[0] != "" && !File.Exists(before[0])) { Program.Log("the earlier wallpaper is gone: " + before[0]); return; }
        api.SetWallpaper(null, before[0]);
        api.SetPosition(int.Parse(before[1]));
    }

    static bool Ours(string file) { return file.StartsWith(Folder + "\\", StringComparison.OrdinalIgnoreCase); }

    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDesktopWallpaper
    {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor, [MarshalAs(UnmanagedType.LPWStr)] string file);
        [return: MarshalAs(UnmanagedType.LPWStr)] string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor);
        [return: MarshalAs(UnmanagedType.LPWStr)] string GetMonitorDevicePathAt(uint i);
        uint GetMonitorDevicePathCount();
        void GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitor, IntPtr rect);
        void SetBackgroundColor(uint c);
        uint GetBackgroundColor();
        void SetPosition(int p);
        int GetPosition();
    }
}
