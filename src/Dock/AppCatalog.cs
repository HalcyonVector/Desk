// Matches an open window to an app in the Start menu, for its name, its icon and pinning it.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

class CatalogApp { public string Id, Name, Program; }

class AppCatalog
{
    volatile List<CatalogApp> apps = new List<CatalogApp>();
    DateTime read = DateTime.MinValue;

    // Reading the whole Start menu takes a second or so, so it happens on its own thread.
    public void Read(Action done)
    {
        if ((DateTime.Now - read).TotalMinutes < 10) return;
        read = DateTime.Now;
        DeskForm.Sta<List<CatalogApp>>(List).ContinueWith(delegate(Task<List<CatalogApp>> reading)
        {
            if (reading.IsFaulted) Program.Log("app list " + reading.Exception.GetBaseException().Message);
            else
            {
                apps = reading.Result;
                done();
            }
        });
    }

    static List<CatalogApp> List()
    {
        var found = new List<CatalogApp>();
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
        foreach (dynamic item in shell.NameSpace("shell:AppsFolder").Items())
        {
            string target = item.ExtendedProperty("System.Link.TargetParsingPath") as string;
            found.Add(new CatalogApp { Id = item.Path, Name = item.Name, Program = target ?? "" });
        }
        return found;
    }

    public CatalogApp ById(string id)
    {
        return id.Length == 0 ? null : apps.Find(app => Same(app.Id, id));
    }

    public CatalogApp Of(AppWindow window)
    {
        var app = ById(window.AppId);
        // A website installed as an app runs inside the browser, and is not the browser.
        if (app != null || window.AppId.IndexOf("_crx_", StringComparison.OrdinalIgnoreCase) >= 0) return app;
        if (window.Program.EndsWith("\\explorer.exe", StringComparison.OrdinalIgnoreCase)) return ById("Microsoft.Windows.Explorer");
        return window.Program.Length == 0 ? null : apps.Find(found => Same(Unversioned(found.Program), Unversioned(window.Program)));
    }

    // Some apps, such as Discord, run from a folder named after their version, which the Start menu leaves out.
    static string Unversioned(string program) { return Regex.Replace(program, @"\\app-[\d.]+\\", "\\"); }

    public static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
}
