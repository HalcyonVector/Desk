// Which folders may turn to glass, and where "all my folders" looks for them.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;

class FolderMark
{
    public string Symbol; // a Segoe Fluent Icons letter
    public Color Colour;
    public string[] Classes; // the ids Windows knows it by, in its own list of folders and under This PC
}

static class GlassPlaces
{
    const int Most = 400;
    const FileAttributes Untouched = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint;
    const int InTheCloud = 0x400000 | 0x1000; // OneDrive folders are reparse points too, but ordinary ones
    static readonly string[] Technical = { "node_modules", "__pycache__", "venv", "env", "WindowsApps", "Program Files", "Program Files (x86)", "SteamLibrary" };

    // Not a whole drive, a network folder, or anything that belongs to Windows or to installed programs.
    public static bool IsAllowed(string path)
    {
        if (path.Length < 4 || path.StartsWith(@"\\")) return false;
        var kept = new[]
        {
            Environment.SpecialFolder.Windows, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86,
            Environment.SpecialFolder.CommonApplicationData, Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.ApplicationData,
        };
        return !kept.Select(Environment.GetFolderPath).Any(root => (path + "\\").StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase));
    }

    // The folders Windows makes for you, each with the symbol and roughly the colour it has in Windows.
    delegate void AddMark(string path, string symbol, Color colour, params string[] classes);
    static Dictionary<string, FolderMark> own;
    static Dictionary<string, FolderMark> Own
    {
        get
        {
            if (own != null) return own;
            var found = new Dictionary<string, FolderMark>(StringComparer.OrdinalIgnoreCase);
            AddMark add = (path, symbol, colour, classes) =>
            {
                if (!string.IsNullOrEmpty(path)) found[path.TrimEnd('\\')] = new FolderMark { Symbol = symbol, Colour = colour, Classes = classes };
            };
            add(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "\uE7F4", Color.FromArgb(34, 166, 200),
                "{B4BFCC3A-DB2C-424C-B029-7FE99A87C641}");
            add(NotchShelf.DownloadsFolder(), "\uE896", Color.FromArgb(26, 168, 124),
                "{374DE290-123F-4565-9164-39C4925E467B}", "{088E3905-0323-4B02-9826-5D99428E115F}");
            add(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "\uE8A5", Color.FromArgb(104, 132, 168),
                "{A8CDFF1C-4878-43BE-B5FD-F8091C1C60D0}", "{D3162B92-9365-467A-956B-92703ACA08AF}");
            add(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "\uE91B", Color.FromArgb(40, 124, 224),
                "{3ADD1653-EB32-4CB0-BBD7-DFA0ABB5ACCA}", "{24AD3AD4-A569-4530-98E1-AB02F9417AA8}");
            add(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "\uE8D6", Color.FromArgb(232, 104, 84),
                "{1CF1260C-4DD0-4EBB-811F-33C572699FDE}", "{3DFDF296-DBEC-4FB4-81D1-6A3438BCF4DE}");
            add(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "\uE714", Color.FromArgb(142, 84, 212),
                "{A0953C92-50DC-43BF-BE83-3742FED03C9C}", "{F86FA3AB-70D2-4FC7-9C99-FCBF05467F3A}");
            return own = found;
        }
    }

    // Null for an ordinary folder.
    public static FolderMark MarkOf(string folder)
    {
        FolderMark mark;
        return Own.TryGetValue(folder, out mark) ? mark : null;
    }

    // Your own folders in Windows, and every other drive built into the laptop.
    static string[] roots;
    static string[] Roots
    {
        get
        {
            if (roots != null) return roots;
            string windows = Path.GetPathRoot(Environment.SystemDirectory);
            var drives = DriveInfo.GetDrives().Where(drive => drive.DriveType == DriveType.Fixed && drive.IsReady).Select(drive => drive.Name);
            return roots = Own.Keys.Concat(drives.Where(name => !name.Equals(windows, StringComparison.OrdinalIgnoreCase))).ToArray();
        }
    }

    // Those places, the folders in them and the ones inside those. A code project counts, but nothing inside it.
    public static List<string> All()
    {
        var found = Roots.Where(place => MarkOf(place) != null && Directory.Exists(place)).ToList();
        foreach (string root in Roots.Where(place => !GitNote.IsProject(place)))
        {
            foreach (string outer in Inside(root))
            {
                found.Add(outer);
                if (!GitNote.IsProject(outer)) found.AddRange(Inside(outer));
            }
        }
        return found.Distinct(StringComparer.OrdinalIgnoreCase).Take(Most).ToList();
    }

    // The ones pinned in File Explorer's sidebar, however deep they are.
    public static List<string> Pinned()
    {
        const string QuickAccess = "shell:::{679f85cb-0220-4080-b29b-5540cc05aab6}";
        var found = new List<string>();
        try
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
            foreach (dynamic item in shell.NameSpace(QuickAccess).Items())
            {
                string path = item.Path;
                if (item.ExtendedProperty("System.Home.IsPinned") == true && IsOnThisLaptop(path) && IsAllowed(path)) found.Add(path);
            }
        }
        catch (Exception problem) { Program.Log("pinned folders " + problem.Message); }
        return found;
    }

    static bool IsOnThisLaptop(string path)
    {
        return Directory.Exists(path) && !path.StartsWith(@"\\") && new DriveInfo(path).DriveType == DriveType.Fixed;
    }

    static IEnumerable<string> Inside(string folder)
    {
        try
        {
            return new DirectoryInfo(folder).GetDirectories().Where(IsOrdinary).Select(inner => inner.FullName).Where(IsAllowed).ToList();
        }
        catch (IOException) { return new string[0]; }
        catch (UnauthorizedAccessException) { return new string[0]; }
    }

    static bool IsOrdinary(DirectoryInfo folder)
    {
        var skipped = ((int)folder.Attributes & InTheCloud) != 0 ? Untouched & ~FileAttributes.ReparsePoint : Untouched;
        return (folder.Attributes & skipped) == 0 && !folder.Name.StartsWith(".") && !folder.Name.StartsWith("$") && !GitNote.IsLinked(folder.FullName)
            && !Technical.Contains(folder.Name, StringComparer.OrdinalIgnoreCase);
    }
}
