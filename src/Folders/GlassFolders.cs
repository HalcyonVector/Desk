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
    public bool Found { get; set; } // by "all my folders", not added by hand
    public string Problem { get; set; } // why it is still yellow, in words
    public string Newest { get; set; } // what the icon was drawn from
    public FolderChange Change { get; set; } // null while the folder is as it was
}

class GlassFolderList
{
    public bool On { get; set; }
    public bool All { get; set; }
    public List<string> LeftOut { get; set; } // taken off the list while "all" is on
    public List<GlassFolder> Folders { get; set; }
}

static class GlassFolders
{
    static readonly TimeSpan AfterStart = TimeSpan.FromSeconds(25), Every = TimeSpan.FromMinutes(10);
    static readonly string SavedFile = Path.Combine(Program.Data, "glass-folders.json");
    static readonly SemaphoreSlim turn = new SemaphoreSlim(1);
    const string Look = "4|"; // change it when the drawing changes, so every icon is drawn again once
    static Timer timer;
    static GlassFolderList list;

    static GlassFolderList List
    {
        get
        {
            if (list != null) return list;
            if (File.Exists(SavedFile)) list = new JavaScriptSerializer().Deserialize<GlassFolderList>(File.ReadAllText(SavedFile));
            list = list ?? new GlassFolderList { On = true, Folders = new List<GlassFolder>() };
            list.LeftOut = list.LeftOut ?? new List<string>();
            anyGlass = HasGlass(list);
            return list;
        }
    }

    static void Save()
    {
        anyGlass = HasGlass(List);
        string next = SavedFile + ".new";
        File.WriteAllText(next, new JavaScriptSerializer().Serialize(List));
        if (File.Exists(SavedFile)) File.Replace(next, SavedFile, null);
        else File.Move(next, SavedFile);
    }

    // Kept apart from the list, because the dock asks while another thread may be changing that.
    static volatile bool anyGlass;
    public static bool AnyGlass { get { return List != null && anyGlass; } }

    static bool HasGlass(GlassFolderList folders) { return folders.On && folders.Folders.Any(folder => folder.Change != null); }

    // what: "state", "on" or "off" for the whole list, "all" or "chosen" for which folders are on it,
    // "add" to choose one, or "remove" with a path.
    public static async Task<object> Answer(Dictionary<string, object> asked)
    {
        string what = (string)asked["what"], said = "";
        string[] chosen = what == "add" ? await Pictures.Choose(true, "Choose a folder to turn to glass") : new string[0];
        await turn.WaitAsync();
        try
        {
            if (what == "on" || what == "off") await Switch(what == "on");
            if (what == "all" || what == "chosen") await UseAll(what == "all");
            if (what == "remove") await Remove((string)asked["path"]);
            if (chosen.Length > 0) said = await Add(chosen[0]);
        }
        finally { turn.Release(); }
        var folders = List.Folders.OrderBy(folder => folder.Problem == null).ThenBy(folder => folder.Found);
        return new Dictionary<string, object>
        {
            { "on", List.On }, { "all", List.All }, { "said", said },
            { "folders", folders.Select(folder => new Dictionary<string, object> { { "path", folder.Path }, { "problem", folder.Problem } }).ToArray() },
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
            if (!List.On) return;
            if (List.All) await Find();
            await Each(List.Folders, TurnToGlass);
        }
        catch (Exception problem) { Program.Log("glass folders " + problem.Message); }
        finally { turn.Release(); }
    }

    // One at a time, so the rest of Desk gets its icons in between.
    static async Task Each(IEnumerable<GlassFolder> folders, Action<GlassFolder> work)
    {
        foreach (var folder in folders.ToArray())
        {
            var one = folder;
            await DeskForm.Sta<object>(delegate { work(one); return null; });
        }
        Save();
    }

    static async Task Switch(bool on)
    {
        List.On = on;
        if (on && List.All) await Find();
        if (on) await Each(List.Folders, TurnToGlass);
        else await Each(List.Folders, folder => TurnBack(folder));
    }

    // Leaving "all" turns back the folders Desk found, and keeps the ones you added yourself.
    static async Task UseAll(bool all)
    {
        List.All = all;
        List.LeftOut.Clear();
        if (all)
        {
            await Switch(true);
            return;
        }
        await Each(List.Folders.Where(folder => folder.Found), folder => { if (TurnBack(folder)) List.Folders.Remove(folder); });
    }

    static Task Find() { return DeskForm.Sta<object>(delegate { FindAll(); return null; }); }

    static void FindAll()
    {
        foreach (string path in GlassPlaces.All().Union(GlassPlaces.Pinned(), StringComparer.OrdinalIgnoreCase))
        {
            if (List.LeftOut.Contains(path, StringComparer.OrdinalIgnoreCase) || List.Folders.Any(folder => Same(folder.Path, path))) continue;
            FolderChange change = null;
            bool own = GlassPlaces.MarkOf(path) != null;
            if (own && !FolderChange.HasWindowsIcon(path)) continue; // you gave it another icon, or what it was isn't known
            if (FolderChange.IsByDesk(path)) change = Inherited(path);
            else if (!own && FolderChange.HasOwnIcon(path)) continue; // it already has a look of its own
            List.Folders.Add(new GlassFolder { Path = path, Found = true, Change = change });
        }
        // Only now, because a folder that was moved has just been matched with the place it left.
        List.Folders.RemoveAll(folder => folder.Found && !Directory.Exists(folder.Path) && Directory.Exists(Path.GetPathRoot(folder.Path)));
        Save();
    }

    // A folder moved or copied with its glass icon: what it looked like before is known from where it came from.
    static FolderChange Inherited(string path)
    {
        var source = List.Folders.FirstOrDefault(folder => folder.Change != null && folder.Change.IsTheOneIn(path));
        return source == null ? new FolderChange() : source.Change.ForCopy();
    }

    // Gives what went wrong, or nothing.
    static async Task<string> Add(string path)
    {
        path = Path.GetFullPath(path).TrimEnd('\\');
        if (List.Folders.Any(folder => Same(folder.Path, path))) return "That folder is already on the list.";
        if (!GlassPlaces.IsAllowed(path)) return "Windows needs that folder as it is. Choose one of your own.";
        List.LeftOut.RemoveAll(left => Same(left, path));
        List.Folders.Add(new GlassFolder { Path = path, Change = FolderChange.IsByDesk(path) ? Inherited(path) : null });
        Save();
        if (List.On) await Each(List.Folders.Skip(List.Folders.Count - 1), TurnToGlass);
        return "";
    }

    static async Task Remove(string path)
    {
        await Each(List.Folders.Where(folder => Same(folder.Path, path)), folder =>
        {
            if (!TurnBack(folder)) return;
            List.Folders.Remove(folder);
            if (List.All) List.LeftOut.Add(folder.Path);
        });
    }

    static bool Same(string one, string other) { return string.Equals(one, other, StringComparison.OrdinalIgnoreCase); }

    static void TurnToGlass(GlassFolder folder)
    {
        try
        {
            if (!Directory.Exists(folder.Path))
            {
                folder.Problem = "This folder isn't there now.";
                return;
            }
            // A project keeps its cover, so new files in it change nothing.
            string cover = ProjectCover.Of(folder.Path);
            var newest = cover != null ? new FileSystemInfo[] { new FileInfo(cover) } : FolderPeek.NewestIn(folder.Path);
            string now = Look + string.Join("|", newest.Select(item => item.Name + "?" + FolderPeek.CameAt(item).Ticks));
            if (folder.Change != null && folder.Newest == now && folder.Change.IsInPlace(folder.Path)) return;
            var pictures = newest.Select(item => FolderPeek.Picture(item.FullName)).ToArray();
            string icon = cover != null
                ? GlassFolderIcon.Draw(folder.Path, pictures[0], new byte[0][])
                : GlassFolderIcon.Draw(folder.Path, null, pictures);
            // Saved before the folder is touched, so it can be put back whatever happens next.
            if (folder.Change == null) folder.Change = FolderChange.Remember(folder.Path);
            Save();
            var own = GlassPlaces.MarkOf(folder.Path);
            if (own != null) SidebarIcon.Wear(own.Classes, icon); // first, as the next line tells File Explorer to look again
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
            var own = GlassPlaces.MarkOf(folder.Path);
            if (own != null) SidebarIcon.TakeOff(own.Classes);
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
