// The picture that stands for a project: the first one in its README, or else its first screenshot.
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

static class ProjectCover
{
    const int LongestReadme = 400 * 1024;
    static readonly string[] Pictures = { ".png", ".jpg", ".jpeg" };
    static readonly Regex Shown = new Regex(@"!\[[^\]]*\]\(\s*<?([^)>\s]+)|<img[^>]+src=[""']([^""']+)", RegexOptions.IgnoreCase);

    // Null for a folder without one. A folder that only holds one code project shows that project's picture.
    public static string Of(string folder)
    {
        string own = InReadme(folder) ?? InScreenshots(folder);
        if (own != null) return own;
        var projects = Directory.GetDirectories(folder).Where(GitNote.IsProject).Take(2).ToArray();
        return projects.Length == 1 ? InReadme(projects[0]) ?? InScreenshots(projects[0]) : null;
    }

    static string InReadme(string folder)
    {
        string readme = Path.Combine(folder, "README.md");
        if (!File.Exists(readme) || new FileInfo(readme).Length > LongestReadme) return null;
        return Shown.Matches(File.ReadAllText(readme)).Cast<Match>()
            .Select(match => match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value)
            .Select(link => Inside(folder, link)).FirstOrDefault(path => path != null);
    }

    // Only a picture kept in the folder itself, never a web address or a path that leads out of it.
    static string Inside(string folder, string link)
    {
        if (link.Contains(":") || !IsPicture(link)) return null;
        try
        {
            string path = Path.GetFullPath(Path.Combine(folder, Uri.UnescapeDataString(link).TrimStart('/', '\\')));
            return path.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase) && File.Exists(path) ? path : null;
        }
        catch (ArgumentException) { return null; } // not a name a file can have
    }

    static string InScreenshots(string folder)
    {
        string shots = Path.Combine(folder, "docs", "screenshots");
        return Directory.Exists(shots) ? Directory.GetFiles(shots).Where(IsPicture).OrderBy(path => path).FirstOrDefault() : null;
    }

    static bool IsPicture(string path) { return Pictures.Any(ending => path.EndsWith(ending, StringComparison.OrdinalIgnoreCase)); }
}
