// What Desk's Start needs from Windows: your name and picture, the apps you pinned, and the power choices.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Win32;

static class StartMenu
{
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
    static readonly string[] Schemes = { "https:", "ms-settings:", "ms-availablenetworks:", "search-ms:" };
    static string PinsFile { get { return Path.Combine(Program.Data, "start-pins.json"); } }

    /* ---------- you ---------- */

    public static object You()
    {
        var name = new StringBuilder(256);
        int length = name.Capacity;
        if (!GetUserNameEx(3, name, ref length) || name.Length == 0) name = new StringBuilder(Environment.UserName);
        return new Dictionary<string, object> { { "name", name.ToString() }, { "picture", Picture() } };
    }

    static string Picture()
    {
        try
        {
            string user = System.Security.Principal.WindowsIdentity.GetCurrent().User.Value;
            using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\AccountPicture\Users\" + user))
            {
                string file = key == null ? null : key.GetValue("Image96") as string;
                return file == null ? "" : "data:image/jpeg;base64," + Convert.ToBase64String(File.ReadAllBytes(file));
            }
        }
        catch (Exception) { return ""; } // your initial stands in for it
    }

    /* ---------- pinned apps: taken over from Windows once, then kept here ---------- */

    public static async Task<object> Pins()
    {
        if (File.Exists(PinsFile))
        {
            try { return Json.DeserializeObject(File.ReadAllText(PinsFile)); }
            catch (ArgumentException) { } // damaged: take them from Windows again
        }
        var pins = await FromWindows();
        if (pins.Count > 0) SavePins(pins);
        return pins;
    }

    public static void SavePins(object pins) { File.WriteAllText(PinsFile, Json.Serialize(pins)); }

    static async Task<List<Dictionary<string, string>>> FromWindows()
    {
        var found = new List<Dictionary<string, string>>();
        string file = Path.Combine(Program.Data, "windows-start.json");
        try
        {
            await Task.Run(delegate { Export(file); });
            var layout = Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(file));
            var apps = await DeskForm.Sta(delegate { return Apps.List(); });
            foreach (Dictionary<string, object> pin in (System.Collections.ArrayList)layout["pinnedList"])
            {
                var app = Find(apps, pin);
                if (app != null && !found.Contains(app)) found.Add(app);
            }
        }
        catch (Exception problem) { Program.Log("start pins " + problem.Message); }
        finally { File.Delete(file); }
        return found;
    }

    // Windows offers its Start layout only through this command.
    static void Export(string file)
    {
        string command = "Export-StartLayout -Path '" + file.Replace("'", "''") + "'";
        var start = new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -Command \"" + command + "\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        using (var process = Process.Start(start))
            if (!process.WaitForExit(20000)) process.Kill();
    }

    static Dictionary<string, string> Find(List<Dictionary<string, string>> apps, Dictionary<string, object> pin)
    {
        object id, link;
        if (pin.TryGetValue("packagedAppId", out id) || pin.TryGetValue("desktopAppId", out id))
            return apps.Find(app => string.Equals(app["id"], (string)id, StringComparison.OrdinalIgnoreCase));
        if (!pin.TryGetValue("desktopAppLink", out link)) return null;
        string name = Path.GetFileNameWithoutExtension((string)link);
        return apps.Find(app => string.Equals(app["name"], name, StringComparison.OrdinalIgnoreCase));
    }

    /* ---------- opening things ---------- */

    public static void RunAsAdministrator(string id)
    {
        try { Process.Start(new ProcessStartInfo("shell:AppsFolder\\" + id) { UseShellExecute = true, Verb = "runas" }); }
        catch (System.ComponentModel.Win32Exception) { } // you said no when Windows asked
    }

    // Websites, Windows' settings pages and file searches. Nothing else can be started from here.
    public static void OpenAddress(string address)
    {
        if (!Schemes.Any(scheme => address.StartsWith(scheme, StringComparison.OrdinalIgnoreCase))) return;
        Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });
    }

    public static async Task Power(string choice)
    {
        if (choice == "lock" || choice == "sleep") await LaptopControls.Set(choice, null);
        else if (choice == "signout") Shutdown("/l");
        else if (choice == "hibernate") Shutdown("/h"); // everything open is still there at the next power on
        else if (choice == "restart") Shutdown("/r /t 0");
        else if (choice == "off") Shutdown("/s /hybrid /t 0"); // hybrid is Windows' fast start, as in its own menu
    }

    // Without forcing apps to close, so one with unsaved work can still stop it.
    static void Shutdown(string how)
    {
        Process.Start(new ProcessStartInfo("shutdown.exe", how) { UseShellExecute = false, CreateNoWindow = true });
    }

    [DllImport("secur32.dll", CharSet = CharSet.Unicode)] static extern bool GetUserNameEx(int form, StringBuilder name, ref int length);
}
