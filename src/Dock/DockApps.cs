// What is on the dock: the apps you keep there, then any others that are open.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

class DockApp
{
    public string Key = ""; // the page's own id for a kept app; the app id or program for the others
    public string Name = "";
    public string Url = "";
    public string AppId = "";
    public bool Kept, WantsYou;
    public bool OnPage; // Desk's own tiles, such as Notes, open on the page
    public Bitmap Icon;
    public bool IsExplorer { get { return AppCatalog.Same(AppId, "Microsoft.Windows.Explorer"); } }
    public List<AppWindow> Windows = new List<AppWindow>();
}

class DockApps
{
    const string LaunchStart = "https://desk.example/launch?id=";
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 };

    readonly AppCatalog catalog = new AppCatalog();
    readonly ConcurrentDictionary<string, Bitmap> icons = new ConcurrentDictionary<string, Bitmap>();
    readonly Action changed; // called from another thread when an icon or the app list is ready
    readonly HashSet<IntPtr> calling = new HashSet<IntPtr>();
    List<DockApp> kept = new List<DockApp>();

    public List<DockApp> All = new List<DockApp>();
    static string SavedFile { get { return Path.Combine(Program.Data, "dock.json"); } }

    public DockApps(Action changed)
    {
        this.changed = changed;
        catalog.Read(changed);
    }

    /* ---------- the apps you keep, remembered so the dock is complete before the page has loaded ---------- */

    public static bool WantedOn()
    {
        try { return File.Exists(SavedFile) && (bool)Read()["on"]; }
        catch (Exception) { return false; } // damaged: the page sends it again
    }

    public static string LaunchUrl(string appId) { return LaunchStart + Uri.EscapeDataString(appId); }

    static Dictionary<string, object> Read()
    {
        return Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(SavedFile));
    }

    public static void Save(Dictionary<string, object> setup) { File.WriteAllText(SavedFile, Json.Serialize(setup)); }

    public static void SaveOn(bool on)
    {
        var setup = new Dictionary<string, object>();
        try { setup = Read(); } catch (Exception) { }
        setup["on"] = on;
        Save(setup);
    }

    public void Load()
    {
        object apps;
        if (!Read().TryGetValue("apps", out apps)) return;
        var before = kept;
        kept = ((System.Collections.IEnumerable)apps).Cast<Dictionary<string, object>>().Select(Kept).ToList();
        foreach (var app in before) if (app.Icon != null) app.Icon.Dispose();
    }

    static DockApp Kept(Dictionary<string, object> saved)
    {
        string url = (string)saved["url"], icon = saved["icon"] as string ?? "";
        var app = new DockApp { Key = (string)saved["id"], Name = (string)saved["name"], Url = url, Kept = true, OnPage = (bool)saved["onPage"] };
        if (url.StartsWith(LaunchStart)) app.AppId = Uri.UnescapeDataString(url.Substring(LaunchStart.Length));
        int comma = icon.IndexOf(',');
        if (comma > 0)
            using (var bytes = new MemoryStream(Convert.FromBase64String(icon.Substring(comma + 1))))
            using (var picture = new Bitmap(bytes))
            {
                app.Icon = new Bitmap(picture);
                DockTile.LiftOff(app.Icon);
            }
        return app;
    }

    public void Move(DockApp app, int to)
    {
        kept.Remove(app);
        kept.Insert(Math.Max(0, Math.Min(kept.Count, to)), app);
        Arrange(false);
    }

    public int KeptCount { get { return kept.Count; } }
    public string[] Order { get { return kept.Select(app => app.Key).ToArray(); } }

    /* ---------- open windows ---------- */

    // An app calls for attention by flashing. It stops once you look at it.
    public void Calls(IntPtr window) { calling.Add(window); }

    // Gives true when something on the dock looks different.
    public bool Arrange(bool readWindows)
    {
        var windows = readWindows ? AppWindows.List() : All.SelectMany(app => app.Windows).ToList();
        string before = Summary();
        calling.Remove(AppWindows.InFront());
        calling.IntersectWith(windows.Select(window => window.Handle));
        foreach (var app in kept) app.Windows = new List<AppWindow>();
        var others = new List<DockApp>();
        foreach (var window in windows)
        {
            var known = catalog.Of(window);
            string id = known != null ? known.Id : window.AppId;
            string key = id.Length > 0 ? id : window.Program;
            var home = kept.Find(app => app.AppId.Length > 0 && Matches(app, window, id))
                ?? others.Find(app => AppCatalog.Same(app.Key, key));
            if (home == null)
            {
                home = new DockApp { Key = key, AppId = known != null ? known.Id : "", Icon = IconOf(known, window) };
                home.Name = known != null ? known.Name : ProgramName(window);
                others.Add(home);
            }
            home.Windows.Add(window);
        }
        // New apps join at the end, so nothing moves under the pointer when you switch windows.
        var order = All.Where(app => !app.Kept).Select(app => app.Key).ToList();
        All = kept.Concat(others.OrderBy(app => Place(order, app.Key))).ToList();
        foreach (var app in All)
        {
            app.Windows = app.Windows.OrderBy(window => window.Handle.ToInt64()).ToList();
            app.WantsYou = app.Windows.Any(window => calling.Contains(window.Handle));
        }
        return Summary() != before;
    }

    static bool Matches(DockApp app, AppWindow window, string id)
    {
        return AppCatalog.Same(app.AppId, id) || AppCatalog.Same(app.AppId, window.AppId) || AppCatalog.Same(app.AppId, window.Program);
    }

    static int Place(List<string> order, string key)
    {
        int at = order.IndexOf(key);
        return at < 0 ? int.MaxValue : at;
    }

    string Summary()
    {
        return string.Join("|", All.Select(app => app.Key + ":" + app.Windows.Count + app.WantsYou + (app.Icon != null)));
    }

    static string ProgramName(AppWindow window)
    {
        try
        {
            string said = System.Diagnostics.FileVersionInfo.GetVersionInfo(window.Program).FileDescription;
            if (!string.IsNullOrWhiteSpace(said)) return said.Trim();
        }
        catch (Exception) { } // no such file, or not readable
        return window.Program.Length > 0 ? Path.GetFileNameWithoutExtension(window.Program) : window.Title;
    }

    /* ---------- icons for apps that are only open ---------- */

    Bitmap IconOf(CatalogApp known, AppWindow window)
    {
        string source = known != null ? "shell:AppsFolder\\" + known.Id : window.Program;
        Bitmap ready;
        if (source.Length == 0) return null;
        if (icons.TryGetValue(source, out ready)) return ready;
        icons[source] = null;
        DeskForm.Sta(delegate { return DockTile.From(size => Apps.IconFrom(source, size)); }).ContinueWith(delegate(Task<Bitmap> reading)
        {
            if (reading.IsFaulted) Program.Log("dock icon " + reading.Exception.GetBaseException().Message);
            if (reading.IsFaulted || reading.Result == null) return;
            DockTile.LiftOff(reading.Result);
            icons[source] = reading.Result;
            changed();
        });
        return null;
    }

    public void Refresh() { catalog.Read(changed); }
}
