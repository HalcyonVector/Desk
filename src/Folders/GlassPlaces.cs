// Which folders may turn to glass, and where "all my folders" looks for them.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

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

    // Your own folders in Windows, and every other drive built into the laptop.
    static string[] roots;
    static string[] Roots
    {
        get
        {
            if (roots != null) return roots;
            var own = new[]
            {
                Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.MyPictures,
                Environment.SpecialFolder.MyMusic, Environment.SpecialFolder.MyVideos,
            };
            string windows = Path.GetPathRoot(Environment.SystemDirectory);
            var drives = DriveInfo.GetDrives().Where(drive => drive.DriveType == DriveType.Fixed && drive.IsReady).Select(drive => drive.Name);
            return own.Select(Environment.GetFolderPath).Concat(new[] { NotchShelf.DownloadsFolder() })
                .Concat(drives.Where(name => !name.Equals(windows, StringComparison.OrdinalIgnoreCase))).Where(path => path.Length > 0).ToArray();
        }
    }

    // The folders in those places and the ones inside them. A code project counts, but nothing inside it.
    public static List<string> All()
    {
        var found = new List<string>();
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
