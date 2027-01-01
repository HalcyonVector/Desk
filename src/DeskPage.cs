// Shows Desk's page, and answers what it asks for: its own files, app icons, photos and public web pages.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

partial class DeskForm
{
    async Task StartWeb()
    {
        var opt = new CoreWebView2EnvironmentOptions(
            // Drawing on the processor: the graphics driver alone adds about 400 MB, for a page that is still almost all the time.
            "--disable-gpu --disable-features=IntensiveWakeUpThrottling --renderer-process-limit=1");
        env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Program.Data, "webview"), opt);
        await web.EnsureCoreWebView2Async(env);
        Program.Mark("browser");
        var c = web.CoreWebView2;
        Protect(c, "/newtab.html");
        // Desk's own page asks for the location only after you pick "my location" or set two places.
        await c.Profile.SetPermissionStateAsync(CoreWebView2PermissionKind.Geolocation, Origin, CoreWebView2PermissionState.Allow);
        c.WebMessageReceived += OnMessage;
        c.ProcessFailed += delegate(object o, CoreWebView2ProcessFailedEventArgs e)
        {
            Program.Log("page process failed: " + e.ProcessFailedKind);
            if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited) BeginInvoke((Action)c.Reload);
        };
        c.Navigate(PageUrl);
    }

    // Keeps a browser view on one of Desk's own pages, which reach files and the internet only through Desk.
    void Protect(CoreWebView2 c, string page)
    {
        var s = c.Settings;
        s.AreDefaultContextMenusEnabled = false;
        s.AreBrowserAcceleratorKeysEnabled = false;
        s.AreDevToolsEnabled = false;
        s.IsStatusBarEnabled = false;
        s.IsZoomControlEnabled = false;
        s.IsPinchZoomEnabled = false;
        s.IsSwipeNavigationEnabled = false;
        s.IsGeneralAutofillEnabled = false;
        s.IsPasswordAutosaveEnabled = false;

        c.AddWebResourceRequestedFilter(Origin + "/*", CoreWebView2WebResourceContext.All);
        c.WebResourceRequested += OnRequest;
        c.NavigationStarting += delegate(object o, CoreWebView2NavigationStartingEventArgs e)
        {
            if (IsPage(e.Uri, page)) return;
            e.Cancel = true;
            if (e.IsUserInitiated) Open(e.Uri);
        };
        c.FrameNavigationStarting += delegate(object o, CoreWebView2NavigationStartingEventArgs e) { if (e.Uri != "about:blank") e.Cancel = true; };
        c.NewWindowRequested += delegate(object o, CoreWebView2NewWindowRequestedEventArgs e)
        {
            e.Handled = true;
            if (e.IsUserInitiated) Open(e.Uri);
        };
        c.DownloadStarting += delegate(object o, CoreWebView2DownloadStartingEventArgs e) { e.Cancel = true; };
    }

    static bool IsPage(string url, string page = "/newtab.html")
    {
        Uri u;
        return Uri.TryCreate(url, UriKind.Absolute, out u) && u.Scheme == "https" && u.Host == "desk.example" && u.AbsolutePath == page;
    }

    // Web links go to the default browser; /launch?id= starts an installed app.
    void Open(string url)
    {
        Uri u;
        if (!Uri.TryCreate(url, UriKind.Absolute, out u)) return;
        arrivals.Expect();
        try
        {
            if (u.Host == "desk.example")
            {
                if (u.AbsolutePath != "/launch") return;
                var id = Query(u, "id");
                if (Apps.Valid(id)) Process.Start(new ProcessStartInfo("explorer.exe", "\"shell:AppsFolder\\" + id + "\"") { UseShellExecute = false });
            }
            else if (u.Scheme == "https" || u.Scheme == "http") Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception x) { Program.Log("open failed " + x.Message); }
    }

    static string Query(Uri u, string key)
    {
        foreach (var part in u.Query.TrimStart('?').Split('&'))
        {
            int i = part.IndexOf('=');
            if (i > 0 && part.Substring(0, i) == key) return Uri.UnescapeDataString(part.Substring(i + 1));
        }
        return "";
    }

    static readonly Dictionary<string, string> Mime = new Dictionary<string, string> {
        { ".html", "text/html; charset=utf-8" }, { ".js", "text/javascript; charset=utf-8" }, { ".css", "text/css; charset=utf-8" },
        { ".jpg", "image/jpeg" }, { ".png", "image/png" }, { ".webp", "image/webp" }, { ".svg", "image/svg+xml" }, { ".woff2", "font/woff2" } };

    string LocalFile(string path)
    {
        bool own = path.StartsWith("/" + OwnPictures + "/"); // your photos are kept with Desk's data, not with the page
        var root = Path.GetFullPath(own ? Program.Data : pageDir) + "\\";
        var full = Path.GetFullPath(Path.Combine(root, Uri.UnescapeDataString(path).TrimStart('/').Replace('/', '\\')));
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(full) && Mime.ContainsKey(Path.GetExtension(full).ToLowerInvariant()) ? full : null;
    }

    CoreWebView2WebResourceResponse Reply(byte[] body, int code, string headers)
    {
        return env.CreateWebResourceResponse(new MemoryStream(body ?? new byte[0]), code, code == 200 ? "OK" : "Error", headers + "\r\nX-Content-Type-Options: nosniff");
    }

    // Addresses that are questions to Desk rather than files.
    static readonly string[] Asked = { "/__fetch", "/__icon", "/__photos", "/__photodays", "/__photo", "/__peek", "/__peekpicture" };

    async void OnRequest(object o, CoreWebView2WebResourceRequestedEventArgs e)
    {
        var u = new Uri(e.Request.Uri);
        if (Array.IndexOf(Asked, u.AbsolutePath) < 0)
        {
            string file = null;
            try { file = LocalFile(u.AbsolutePath); } catch (ArgumentException) { }
            e.Response = file == null ? Reply(null, 404, "Content-Type: text/plain")
                : Reply(File.ReadAllBytes(file), 200, "Content-Type: " + Mime[Path.GetExtension(file).ToLowerInvariant()] + "\r\nCache-Control: no-cache");
            return;
        }
        // Only the page's own fetch() can add this header, so tags in the page can't reach these.
        if (!e.Request.Headers.Contains("X-Desk")) { e.Response = Reply(null, 403, "Content-Type: text/plain"); return; }
        var wait = e.GetDeferral();
        try
        {
            if (u.AbsolutePath == "/__icon")
            {
                var id = Query(u, "id");
                byte[] png = Apps.Valid(id) ? await Sta(delegate
                {
                    if (Query(u, "tile") == "1") return DockTile.Png(size => Apps.Icon(id, size)); // as on the dock
                    return Apps.Icon(id, Query(u, "small") == "1" ? 48 : 256);
                }) : null;
                e.Response = Reply(png, png == null ? 404 : 200, "Content-Type: image/png");
            }
            else if (u.AbsolutePath == "/__photos")
            {
                var all = await Task.Run(delegate { return Pictures.List(Query(u, "d")); });
                e.Response = Reply(System.Text.Encoding.UTF8.GetBytes(Json.Serialize(all)), 200, "Content-Type: application/json");
            }
            else if (u.AbsolutePath == "/__photodays")
            {
                var days = await Task.Run(delegate { return PictureDates.On(Query(u, "d"), int.Parse(Query(u, "m")), int.Parse(Query(u, "n"))); });
                e.Response = Reply(System.Text.Encoding.UTF8.GetBytes(Json.Serialize(days)), 200, "Content-Type: application/json");
            }
            else if (u.AbsolutePath == "/__peek")
            {
                var inside = await Task.Run(delegate { return FolderPeek.Look(Query(u, "d")); });
                e.Response = Reply(System.Text.Encoding.UTF8.GetBytes(Json.Serialize(inside)), 200, "Content-Type: application/json\r\nCache-Control: no-store");
            }
            else if (u.AbsolutePath == "/__peekpicture")
            {
                var picture = await Sta(delegate { return FolderPeek.Preview(Query(u, "f")); });
                e.Response = Reply(picture, picture == null ? 404 : 200, "Content-Type: image/png\r\nCache-Control: no-store");
            }
            else if (u.AbsolutePath == "/__photo")
                e.Response = Reply(await Pictures.Read(Query(u, "f"), int.Parse(Query(u, "w")), int.Parse(Query(u, "h"))), 200, "Content-Type: image/jpeg\r\nCache-Control: no-store");
            else
            {
                var r = await Task.Run(delegate { return Outside.Get(Query(u, "u")); });
                e.Response = Reply(r.Body, r.Code, "Content-Type: " + r.Type + "\r\nX-Final-Url: " + r.Url + "\r\nCache-Control: no-store");
            }
        }
        catch (Exception x)
        {
            Program.Log("request failed: " + x.GetBaseException().Message);
            e.Response = Reply(null, 502, "Content-Type: text/plain");
        }
        finally { wait.Complete(); }
    }

    // Windows shares its shell objects between threads, so two scans at once would break each other.
    static readonly object shellTurn = new object();
    static T OneAtATime<T>(Func<T> work) { lock (shellTurn) return work(); }

    public static Task<T> Sta<T>(Func<T> work)
    {
        var t = new TaskCompletionSource<T>();
        var th = new Thread((ThreadStart)delegate { try { t.SetResult(OneAtATime(work)); } catch (Exception x) { t.SetException(x); } });
        th.SetApartmentState(ApartmentState.STA);
        th.IsBackground = true;
        th.Start();
        return t.Task;
    }
}
