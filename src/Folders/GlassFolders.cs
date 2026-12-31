// Glass icons on real Windows folders: which folders have one, the switch for all of them,
// and drawing them again when something new arrives inside.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

class GlassFolder
{
    public string Path { get; set; }
    public string Problem { get; set; } // why it is still yellow, in words
    public string Newest { get; set; } // what the icon was drawn from
    public FolderChange Change { get; set; } // null while the folder is as it was
}

class GlassFolderList
{
    public bool On { get; set; }
    public List<GlassFolder> Folders { get; set; }
}

static class GlassFolders
{
    static readonly TimeSpan AfterStart = TimeSpan.FromSeconds(25), Every = TimeSpan.FromMinutes(10);
    static readonly string SavedFile = Path.Combine(Program.Data, "glass-folders.json");
    static readonly SemaphoreSlim turn = new SemaphoreSlim(1);
    static Timer timer;
    static GlassFolderList list;

    static GlassFolderList List
    {
        get
        {
            if (list != null) return list;
            if (File.Exists(SavedFile)) list = new JavaScriptSerializer().Deserialize<GlassFolderList>(File.ReadAllText(SavedFile));
            return list = list ?? new GlassFolderList { On = true, Folders = new List<GlassFolder>() };
        }
    }

    static void Save()
    {
        string next = SavedFile + ".new";
        File.WriteAllText(next, new JavaScriptSerializer().Serialize(List));
        if (File.Exists(SavedFile)) File.Replace(next, SavedFile, null);
        else File.Move(next, SavedFile);
    }

    // what: "state", "on" or "off" for all of them, "add" to choose one, or "remove" with a path.
    public static async Task<object> Answer(Dictionary<string, object> asked)
    {
        string what = (string)asked["what"], said = "";
        string[] chosen = what == "add" ? await Pictures.Choose(true, "Choose a folder to turn to glass") : null;
        await turn.WaitAsync();
        try
        {
            await DeskForm.Sta<object>(delegate
            {
                if (what == "on" || what == "off") Switch(what == "on");
                if (what == "remove") Remove((string)asked["path"]);
                if (chosen != null && chosen.Length > 0) said = Add(chosen[0]);
                return null;
            });
        }
        finally { turn.Release(); }
        return new Dictionary<string, object>
        {
            { "on", List.On }, { "said", said },
            { "folders", List.Folders.Select(folder => new Dictionary<string, object> { { "path", folder.Path }, { "problem", folder.Problem } }).ToArray() },
        };
    }

    public static void KeepFresh()
    {
        if (timer == null) timer = new Timer(async delegate { await Refresh(); }, null, AfterStart, Every);
    }

    static async Task Refresh()
    {
        if (!File.Exists(SavedFile)) return;
        await turn.WaitAsync();
        try
        {
            await DeskForm.Sta<object>(delegate
            {
                if (List.On) foreach (var folder in List.Folders) TurnToGlass(folder);
                return null;
            });
        }
        catch (Exception problem) { Program.Log("glass folders " + problem.Message); }
        finally { turn.Release(); }
    }

    static void Switch(bool on)
    {
        List.On = on;
        Save();
        foreach (var folder in List.Folders)
        {
            if (on) TurnToGlass(folder);
            else TurnBack(folder);
        }
    }

    // Gives what went wrong, or nothing.
    static string Add(string path)
    {
        path = Path.GetFullPath(path).TrimEnd('\\');
        if (List.Folders.Any(folder => Same(folder.Path, path))) return "That folder is already on the list.";
        if (!IsAllowed(path)) return "Windows needs that folder as it is. Choose one of your own.";
        List.Folders.Add(new GlassFolder { Path = path });
        Save();
        if (List.On) TurnToGlass(List.Folders.Last());
        return "";
    }

    static void Remove(string path)
    {
        var folder = List.Folders.FirstOrDefault(one => Same(one.Path, path));
        if (folder == null || !TurnBack(folder)) return;
        List.Folders.Remove(folder);
        Save();
    }

    static bool Same(string one, string other) { return string.Equals(one, other, StringComparison.OrdinalIgnoreCase); }

    // Not a whole drive, a network folder, or anything that belongs to Windows or to installed programs.
    static bool IsAllowed(string path)
    {
        if (path.Length < 4 || path.StartsWith(@"\\")) return false;
        var kept = new[]
        {
            Environment.SpecialFolder.Windows, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86,
            Environment.SpecialFolder.CommonApplicationData, Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.ApplicationData,
        };
        return !kept.Select(Environment.GetFolderPath).Any(root => (path + "\\").StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase));
    }

    static void TurnToGlass(GlassFolder folder)
    {
        try
        {
            if (!Directory.Exists(folder.Path))
            {
                folder.Problem = "This folder isn't there now.";
                return;
            }
            var newest = FolderPeek.NewestIn(folder.Path);
            string now = string.Join("|", newest.Select(item => item.Name + "?" + FolderPeek.CameAt(item).Ticks));
            if (folder.Change != null && folder.Newest == now && folder.Change.IsInPlace(folder.Path)) return;
            string icon = GlassFolderIcon.Draw(newest.Select(item => FolderPeek.Picture(item.FullName)).ToArray());
            // Saved before the folder is touched, so it can be put back whatever happens next.
            if (folder.Change == null) folder.Change = FolderChange.Remember(folder.Path);
            Save();
            folder.Change.Wear(folder.Path, icon);
            folder.Newest = now;
            folder.Problem = null;
        }
        catch (Exception problem)
        {
            Program.Log("glass folder " + problem.Message);
            folder.Problem = "Windows wouldn't let Desk change this folder.";
        }
        finally { Save(); }
    }

    // False when the folder can't be reached, so it stays on the list and can be put back later.
    static bool TurnBack(GlassFolder folder)
    {
        try
        {
            if (folder.Change == null) return true;
            if (!Directory.Exists(folder.Path))
            {
                bool driveIsThere = Directory.Exists(Path.GetPathRoot(folder.Path));
                folder.Problem = driveIsThere ? null : "Connect its drive to put it back.";
                if (driveIsThere) folder.Change = null; // deleted or moved
                return driveIsThere;
            }
            folder.Change.Undo(folder.Path);
            folder.Change = null;
            folder.Problem = null;
            return true;
        }
        catch (Exception problem)
        {
            Program.Log("glass folder " + problem.Message);
            folder.Problem = "Windows wouldn't let Desk put this folder back.";
            return false;
        }
        finally { Save(); }
    }
}
