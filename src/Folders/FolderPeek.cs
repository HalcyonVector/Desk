// The glass folder widget: the newest things in one folder, and a small picture of each.
// Only folders picked for the widget can be looked into, and nothing inside their own folders.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

static class FolderPeek
{
    const int Shown = 3, PreviewSize = 160;
    const int OnlineOnly = 0x400000 | 0x1000; // reading one of these would download it
    static readonly string SavedFile = Path.Combine(Program.Data, "peek-folders.txt");

    static string[] Folders() { return File.Exists(SavedFile) ? File.ReadAllLines(SavedFile) : new string[0]; }

    static bool Same(string one, string other)
    {
        return string.Equals(one.TrimEnd('\\'), other.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
    }

    static bool Picked(string folder) { return folder != null && Folders().Any(picked => Same(picked, folder)); }

    static bool IsInside(string path)
    {
        return Path.IsPathRooted(path) && Picked(Path.GetDirectoryName(Path.GetFullPath(path)));
    }

    public static async Task<string[]> Choose()
    {
        var got = await Pictures.Choose(true, "Choose the folder for this card");
        got = got.Where(folder => !folder.StartsWith(@"\\")).ToArray(); // Windows can hang looking for network folders
        if (got.Length > 0) File.WriteAllLines(SavedFile, Folders().Concat(got).Distinct(StringComparer.OrdinalIgnoreCase));
        return got;
    }

    public static object Look(string folder)
    {
        if (!Picked(folder)) throw new UnauthorizedAccessException("folder was not picked");
        var all = Inside(folder);
        var newest = Newest(all).Select(item => new Dictionary<string, object>
        {
            { "path", item.FullName }, { "name", item.Name }, { "folder", item is DirectoryInfo }, { "at", CameAt(item).Ticks.ToString() },
            { "opens", Recent.Openable(item.FullName) },
        });
        return new Dictionary<string, object> { { "count", all.Count }, { "newest", newest.ToArray() } };
    }

    static List<FileSystemInfo> Inside(string folder)
    {
        const FileAttributes OutOfSight = FileAttributes.Hidden | FileAttributes.System;
        return new DirectoryInfo(folder).EnumerateFileSystemInfos()
            .Where(item => (item.Attributes & OutOfSight) == 0 && !NotchShelf.IsUnfinished(item.Extension)).ToList();
    }

    static IEnumerable<FileSystemInfo> Newest(List<FileSystemInfo> all) { return all.OrderByDescending(CameAt).Take(Shown); }

    public static FileSystemInfo[] NewestIn(string folder) { return Newest(Inside(folder)).ToArray(); }

    // A file copied or unpacked here keeps its old date, so the day it arrived counts too.
    public static DateTime CameAt(FileSystemInfo item)
    {
        return item.CreationTimeUtc > item.LastWriteTimeUtc ? item.CreationTimeUtc : item.LastWriteTimeUtc;
    }

    public static byte[] Preview(string path)
    {
        if (!IsInside(path)) throw new UnauthorizedAccessException("file is not in a picked folder");
        return Picture(path);
    }

    public static byte[] Picture(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path)) return null;
        if (((int)File.GetAttributes(path) & OnlineOnly) != 0) return null;
        return Apps.PreviewOf(path, PreviewSize);
    }

    // Programs and shortcuts are never started from here: their folder opens with them selected.
    public static void Open(string path)
    {
        if (!IsInside(path)) return;
        if (Recent.Openable(path)) Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        else if (File.Exists(path)) Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"") { UseShellExecute = false });
    }
}
