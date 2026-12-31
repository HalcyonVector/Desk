// The files kept on the shelf. Only their places are remembered: the files stay where they are.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

class NotchShelf : IDisposable
{
    public const int Most = 10;
    const int KeptPreviews = 30;
    static readonly string SavedFile = Path.Combine(Program.Data, "shelf.txt");

    public List<string> Files = new List<string>();
    public List<string> Downloads = new List<string>();
    public Action Changed = delegate { };
    readonly Dictionary<string, Bitmap> previews = new Dictionary<string, Bitmap>();
    bool reading, gone;

    public void Remember()
    {
        try
        {
            if (!File.Exists(SavedFile)) return;
            Files = File.ReadAllLines(SavedFile).Where(file => file.Length > 0).Take(Most).ToList();
        }
        catch (IOException problem) { Program.Log("shelf " + problem.Message); }
    }

    // The newest go first, and push the oldest off a full shelf.
    public void Put(string[] dropped)
    {
        Files = dropped.Concat(Files).Distinct(StringComparer.OrdinalIgnoreCase).Take(Most).ToList();
        Save();
    }

    public void Take(string file)
    {
        Files.Remove(file);
        Save();
    }

    public void Clear()
    {
        Files.Clear();
        Save();
    }

    void Save()
    {
        try { File.WriteAllLines(SavedFile, Files); }
        catch (IOException problem) { Program.Log("shelf " + problem.Message); }
        Read();
        Changed();
    }

    // Leaves out files that have been moved or deleted since, and looks for new downloads.
    public async void Read()
    {
        if (reading) return;
        reading = true;
        try
        {
            var before = Files;
            var there = await Task.Run(() => before.Where(file => File.Exists(file) || Directory.Exists(file)).ToList());
            var newest = await Task.Run(() => NewestDownloads());
            if (gone) return;
            bool same = Files != before || there.Count == before.Count;
            if (!same) Files = there;
            if (!same || !newest.SequenceEqual(Downloads))
            {
                Downloads = newest;
                Changed();
            }
            foreach (string file in Files.Concat(Downloads).ToArray()) await FindPreview(file);
        }
        catch (Exception problem) { Program.Log("shelf " + problem.Message); }
        finally { reading = false; }
    }

    static List<string> NewestDownloads()
    {
        var folder = new DirectoryInfo(DownloadsFolder());
        if (!folder.Exists) return new List<string>();
        return folder.EnumerateFiles()
            .Where(file => (file.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0)
            .Where(file => !IsUnfinished(file.Extension))
            .OrderByDescending(file => file.CreationTimeUtc).Take(5).Select(file => file.FullName).ToList();
    }

    public static bool IsUnfinished(string extension)
    {
        return new[] { ".crdownload", ".part", ".tmp", ".partial" }.Contains(extension.ToLowerInvariant());
    }

    // Windows lets this folder be moved, and keeps its place here.
    public static string DownloadsFolder()
    {
        const string Folders = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Shell Folders";
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var said = Microsoft.Win32.Registry.GetValue(Folders, "{374DE290-123F-4565-9164-39C4925E467B}", null) as string;
        return said ?? Path.Combine(home, "Downloads");
    }

    public Bitmap PreviewOf(string file)
    {
        Bitmap ready;
        return previews.TryGetValue(file, out ready) ? ready : null;
    }

    async Task FindPreview(string file)
    {
        if (previews.ContainsKey(file) || gone) return;
        if (previews.Count >= KeptPreviews) ForgetPreviews();
        previews[file] = null;
        var png = await DeskForm.Sta(delegate { return Apps.PreviewOf(file, 96); });
        if (png == null || gone) return;
        using (var stream = new MemoryStream(png))
        using (var whole = Image.FromStream(stream)) previews[file] = new Bitmap(whole);
        Changed();
    }

    void ForgetPreviews()
    {
        foreach (var picture in previews.Values) if (picture != null) picture.Dispose();
        previews.Clear();
    }

    public void Dispose()
    {
        gone = true;
        ForgetPreviews();
    }
}
