// What the page's laptop widgets show: hardware readings, what is playing, and recent files.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Windows.Foundation;
using Windows.Media.Control;

// Battery, processor, memory, storage and network readings.
static class Laptop
{
    [StructLayout(LayoutKind.Sequential)] struct MEMORYSTATUSEX { public uint length, load; public ulong total, free, pageTotal, pageFree, virtTotal, virtFree, ext; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

    static long idle, spent, bytes;
    static double cpu;
    static DateTime netAt;

    public static object Read()
    {
        long i, k, u;
        if (GetSystemTimes(out i, out k, out u))
        {
            long total = k + u; // kernel time already includes idle time
            if (spent > 0 && total > spent) cpu = 100.0 * (1 - (double)(i - idle) / (total - spent));
            idle = i; spent = total;
        }
        var mem = new MEMORYSTATUSEX { length = 64 };
        GlobalMemoryStatusEx(ref mem);
        var disk = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
        long now = 0;
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
            if (n.OperationalStatus == OperationalStatus.Up
                && (n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 || n.NetworkInterfaceType == NetworkInterfaceType.Ethernet)
                && n.GetIPProperties().GatewayAddresses.Count > 0) now += n.GetIPv4Statistics().BytesReceived;
        double seconds = (DateTime.UtcNow - netAt).TotalSeconds;
        double down = seconds > 0 && seconds < 30 && now >= bytes ? (now - bytes) / seconds : 0;
        bytes = now; netAt = DateTime.UtcNow;
        var power = SystemInformation.PowerStatus;
        bool battery = (int)power.BatteryChargeStatus != 255 && (power.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) == 0;
        return new Dictionary<string, object> {
            { "cpu", Math.Max(0, Math.Min(100, Math.Round(cpu))) },
            { "memUsed", mem.total - mem.free }, { "memTotal", mem.total },
            { "diskFree", disk.AvailableFreeSpace }, { "diskTotal", disk.TotalSize }, { "disk", disk.Name.Substring(0, 2) },
            { "down", Math.Round(down) },
            { "battery", battery ? (object)Math.Round(power.BatteryLifePercent * 100) : null },
            { "plugged", power.PowerLineStatus == PowerLineStatus.Online },
            { "minutes", power.BatteryLifeRemaining > 0 ? (object)(power.BatteryLifeRemaining / 60) : null } };
    }
}

// Whatever Windows says is playing (Spotify, a browser tab, a video player), and its buttons.
static class Media
{
    static GlobalSystemMediaTransportControlsSessionManager manager;
    static string chosen; // the player last used in the widget. Windows would jump to another one as soon as this is paused
    static HashSet<string> already = new HashSet<string>(); // players that were playing then, so they don't take over

    // The built-in compiler can't await Windows' operations by itself.
    static Task<T> Wait<T>(IAsyncOperation<T> work)
    {
        var done = new TaskCompletionSource<T>();
        work.Completed = delegate(IAsyncOperation<T> w, AsyncStatus status)
        {
            if (status == AsyncStatus.Completed) done.TrySetResult(w.GetResults());
            else done.TrySetException(w.ErrorCode ?? new OperationCanceledException());
        };
        return done.Task;
    }

    static bool IsPlaying(GlobalSystemMediaTransportControlsSession s) { return s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing; }

    static async Task<GlobalSystemMediaTransportControlsSession> Session()
    {
        if (manager == null) manager = await Wait(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
        var all = manager.GetSessions();
        var mine = all.FirstOrDefault(x => x.SourceAppUserModelId == chosen);
        if (mine == null) return manager.GetCurrentSession();
        var playing = all.Where(IsPlaying).Select(x => x.SourceAppUserModelId).ToList();
        already.IntersectWith(playing);
        if (IsPlaying(mine) || playing.All(already.Contains)) return mine;
        chosen = null; // something else was started since: show that
        return manager.GetCurrentSession();
    }

    // have: the track the page already shows, so its cover is not sent again.
    public static async Task<object> Now(string have)
    {
        try
        {
            var s = await Session();
            if (s == null) return null;
            var p = await Wait(s.TryGetMediaPropertiesAsync());
            if (p == null || string.IsNullOrEmpty(p.Title)) return null;
            var info = s.GetPlaybackInfo();
            var line = s.GetTimelineProperties();
            bool playing = info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            double length = (line.EndTime - line.StartTime).TotalSeconds, at = (line.Position - line.StartTime).TotalSeconds;
            if (playing && line.LastUpdatedTime.Year > 2000) at += (DateTimeOffset.Now - line.LastUpdatedTime).TotalSeconds;
            var key = s.SourceAppUserModelId + "|" + p.Title + "|" + p.Artist + "|" + (p.Thumbnail != null);
            return new Dictionary<string, object> {
                { "key", key }, { "title", p.Title }, { "artist", p.Artist }, { "app", s.SourceAppUserModelId },
                { "playing", playing }, { "length", Math.Round(length) }, { "at", Math.Round(Math.Max(0, Math.Min(length, at)), 1) },
                { "players", manager.GetSessions().Select(x => x.SourceAppUserModelId).Distinct().ToArray() },
                { "seek", info.Controls.IsPlaybackPositionEnabled },
                { "shuffle", info.Controls.IsShuffleEnabled ? (object)(info.IsShuffleActive ?? false) : null },
                { "repeat", info.Controls.IsRepeatEnabled ? (info.AutoRepeatMode ?? Windows.Media.MediaPlaybackAutoRepeatMode.None).ToString() : null },
                { "next", info.Controls.IsNextEnabled }, { "prev", info.Controls.IsPreviousEnabled },
                { "art", key != have && p.Thumbnail != null ? await Cover(p.Thumbnail) : null } };
        }
        catch (Exception x) { Program.Log("media: " + x.Message); manager = null; return null; }
    }

    static async Task<string> Cover(Windows.Storage.Streams.IRandomAccessStreamReference source)
    {
        try
        {
            var picture = await Wait(source.OpenReadAsync());
            if (picture.Size == 0 || picture.Size > 8 * 1024 * 1024) return null;
            var reader = new Windows.Storage.Streams.DataReader(picture);
            var data = new byte[await Wait(reader.LoadAsync((uint)picture.Size))];
            reader.ReadBytes(data);
            using (var all = new MemoryStream(data))
            {
                using (var img = Image.FromStream(all))
                {
                    int side = Math.Min(img.Width, img.Height), size = Math.Min(360, side);
                    using (var square = new Bitmap(size, size, PixelFormat.Format24bppRgb))
                    using (var g = Graphics.FromImage(square))
                    using (var to = new MemoryStream())
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.DrawImage(img, new Rectangle(0, 0, size, size), (img.Width - side) / 2, (img.Height - side) / 2, side, side, GraphicsUnit.Pixel);
                        square.Save(to, ImageFormat.Jpeg);
                        return "data:image/jpeg;base64," + Convert.ToBase64String(to.ToArray());
                    }
                }
            }
        }
        catch (Exception) { return null; } // some players offer a cover that can't be read
    }

    // key: toggle, next, prev, shuffle, repeat, "seek 93.5" in seconds, or "use" to only show that player.
    // app: the player the widget is showing. Nothing else is ever touched.
    public static async Task Press(string app, string key)
    {
        if (app == null || key == null) return;
        await Session();
        var all = manager.GetSessions();
        var s = all.FirstOrDefault(x => x.SourceAppUserModelId == app);
        if (s == null) return;
        chosen = app;
        already = new HashSet<string>(all.Where(IsPlaying).Select(x => x.SourceAppUserModelId));
        if (key == "toggle") await Wait(s.TryTogglePlayPauseAsync());
        else if (key == "next") await Wait(s.TrySkipNextAsync());
        else if (key == "prev") await Wait(s.TrySkipPreviousAsync());
        else if (key == "shuffle") await Wait(s.TryChangeShuffleActiveAsync(!(s.GetPlaybackInfo().IsShuffleActive ?? false)));
        else if (key == "repeat")
        {
            var mode = s.GetPlaybackInfo().AutoRepeatMode ?? Windows.Media.MediaPlaybackAutoRepeatMode.None; // off, the whole list, this song
            await Wait(s.TryChangeAutoRepeatModeAsync(mode == Windows.Media.MediaPlaybackAutoRepeatMode.None ? Windows.Media.MediaPlaybackAutoRepeatMode.List : mode == Windows.Media.MediaPlaybackAutoRepeatMode.List ? Windows.Media.MediaPlaybackAutoRepeatMode.Track : Windows.Media.MediaPlaybackAutoRepeatMode.None));
        }
        else if (key.StartsWith("seek "))
        {
            double to;
            var line = s.GetTimelineProperties();
            if (!double.TryParse(key.Substring(5), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out to)) return;
            to = Math.Max(0, Math.Min((line.EndTime - line.StartTime).TotalSeconds, to));
            await Wait(s.TryChangePlaybackPositionAsync((line.StartTime + TimeSpan.FromSeconds(to)).Ticks));
        }
    }
}

// The documents and folders Windows lists as recently opened.
static class Recent
{
    static readonly string Links = Environment.GetFolderPath(Environment.SpecialFolder.Recent);
    static readonly string[] Programs = { ".exe", ".bat", ".cmd", ".com", ".ps1", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".msi", ".scr", ".reg", ".lnk", ".url", ".hta", ".jar", ".pif", ".cpl", ".msc", ".chm", ".appref-ms" };

    static string Target(string link)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        try { return shell.CreateShortcut(link).TargetPath as string ?? ""; }
        finally { Marshal.ReleaseComObject(shell); }
    }

    public static bool Openable(string path)
    {
        if (path.Length < 4 || path.StartsWith(@"\\")) return false; // Windows can hang looking for network folders
        return Directory.Exists(path) || (File.Exists(path) && !Programs.Contains(Path.GetExtension(path).ToLowerInvariant()));
    }

    public static object List()
    {
        var found = new List<object>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in new DirectoryInfo(Links).GetFiles("*.lnk").OrderByDescending(x => x.LastWriteTimeUtc).Take(60))
        {
            string path;
            try { path = Target(f.FullName); if (!Openable(path) || !seen.Add(path)) continue; } catch (Exception) { continue; }
            found.Add(new Dictionary<string, object> { { "id", f.Name }, { "name", Path.GetFileName(path) }, { "folder", Directory.Exists(path) },
                { "place", Path.GetFileName(Path.GetDirectoryName(path) ?? "") }, { "at", (f.LastWriteTimeUtc - new DateTime(1970, 1, 1)).TotalMilliseconds } });
            if (found.Count == 10) break;
        }
        return found;
    }

    public static void Open(string id)
    {
        if (id != Path.GetFileName(id) || !id.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return;
        var link = Path.Combine(Links, id);
        if (!File.Exists(link)) return;
        var path = Target(link);
        if (Openable(path)) Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    // Only ever a folder on this laptop, never a file or a program.
    public static bool OpenFolder(string path)
    {
        try
        {
            if (!Path.IsPathRooted(path) || !Openable(path) || !Directory.Exists(path)) return false;
            Process.Start(new ProcessStartInfo("explorer.exe", "\"" + Path.GetFullPath(path).TrimEnd('\\') + (path.Length < 4 ? "\\" : "") + "\"") { UseShellExecute = false });
            return true;
        }
        catch (Exception x) { Program.Log("open folder failed " + x.Message); return false; }
    }
}
