// Asks Git, on this laptop only, to leave out the desktop.ini in a code project.
// It goes in .git/info/exclude, which is never committed or pushed.
using System;
using System.IO;
using System.Text;

static class GitNote
{
    const string Note = "# The folder's icon, set by Desk\n/desktop.ini\n";
    static readonly Encoding EveryByte = Encoding.GetEncoding(28591); // reads and writes any file without changing it

    public static bool IsProject(string folder) { return Directory.Exists(Path.Combine(folder, ".git")); }

    // A worktree or submodule keeps its Git files elsewhere, so there is no list of its own to add to.
    public static bool IsLinked(string folder) { return File.Exists(Path.Combine(folder, ".git")); }

    static string ExcludeFile(string folder) { return Path.Combine(folder, ".git", "info", "exclude"); }

    // Gives what was added, or null when there was nothing to add.
    public static string Add(string folder)
    {
        if (!IsProject(folder)) return null;
        string file = ExcludeFile(folder);
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        string text = File.Exists(file) ? File.ReadAllText(file, EveryByte) : "";
        if (text.Contains(Note)) return null;
        string added = (text.Length == 0 || text.EndsWith("\n") ? "" : "\n") + Note;
        File.AppendAllText(file, added, EveryByte);
        return added;
    }

    public static void Remove(string folder, string added)
    {
        string file = ExcludeFile(folder);
        if (added == null || !File.Exists(file)) return;
        string text = File.ReadAllText(file, EveryByte);
        int place = text.IndexOf(added, StringComparison.Ordinal);
        if (place >= 0) File.WriteAllText(file, text.Remove(place, added.Length), EveryByte);
    }
}
