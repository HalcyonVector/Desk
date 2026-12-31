// Notices when the sound moves to another device, such as headphones that were just connected.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

class HeadphoneWatch
{
    static readonly TimeSpan Often = TimeSpan.FromSeconds(4);

    public Action<string, string> Say = delegate { };
    HashSet<string> known; // the devices that were there last time
    DateTime looked = DateTime.MinValue;
    bool looking;

    public async void Look()
    {
        if (looking || DateTime.Now - looked < Often) return;
        looking = true;
        try { Compare(await Task.Run(() => Sound.Outputs())); }
        catch (Exception problem) { Program.Log("headphones " + problem.Message); }
        finally
        {
            looking = false;
            looked = DateTime.Now;
        }
    }

    // Only a device that has just appeared is news. Choosing another one yourself is not.
    public void Compare(List<Dictionary<string, object>> outputs)
    {
        var now = new HashSet<string>();
        foreach (var output in outputs)
        {
            string id = (string)output["id"];
            now.Add(id);
            if (known != null && !known.Contains(id) && (bool)output["on"]) Say(ShortName((string)output["name"]), "Sound plays here now");
        }
        known = now;
    }

    // "Headphones (WH-1000XM4 Stereo)" is known to people as WH-1000XM4.
    public static string ShortName(string name)
    {
        int open = name.IndexOf('('), close = name.LastIndexOf(')');
        string inside = open >= 0 && close > open ? name.Substring(open + 1, close - open - 1) : "";
        foreach (string end in new[] { " Stereo", " Hands-Free AG Audio", " Hands-Free" })
            if (inside.EndsWith(end)) inside = inside.Substring(0, inside.Length - end.Length);
        bool maker = inside.Length == 0 || inside.Contains("Audio") || inside.Contains("Realtek");
        return (maker ? name.Substring(0, open > 0 ? open : name.Length).Trim() : inside) + " connected";
    }
}
