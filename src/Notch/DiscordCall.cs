// Whether Discord is in a call. Windows keeps note of when each app uses the microphone, and Discord uses it for
// as long as a call lasts. Nothing is asked of Discord itself.
using System;
using System.IO;
using System.Linq;
using Microsoft.Win32;

class DiscordCall
{
    const string MicrophoneUse =
        @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone\NonPackaged";
    static readonly TimeSpan Short = TimeSpan.FromSeconds(3); // Discord also tries the microphone out for a moment

    public bool On;
    public DateTime Since;
    public readonly string Program = Newest(); // empty when Discord isn't installed

    // Gives true when a call has started or ended.
    public bool Look()
    {
        bool before = On;
        On = false;
        using (var all = Registry.CurrentUser.OpenSubKey(MicrophoneUse))
        {
            if (all == null) return before;
            foreach (string name in all.GetSubKeyNames().Where(IsDiscord))
                using (var app = all.OpenSubKey(name))
                {
                    long start = Time(app, "LastUsedTimeStart"), stop = Time(app, "LastUsedTimeStop");
                    if (start == 0 || stop != 0) continue;
                    var since = DateTime.FromFileTime(start);
                    if (DateTime.Now - since < Short || !IsOpen(name)) continue;
                    On = true;
                    Since = since;
                }
        }
        return before != On;
    }

    // Discord, Discord Canary and Discord PTB each keep their versions in folders of their own.
    static string Newest()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return new DirectoryInfo(home).GetDirectories("Discord*")
            .SelectMany(folder => folder.GetDirectories("app-*").Select(version => new
            {
                Program = Path.Combine(version.FullName, folder.Name + ".exe"),
                Made = version.CreationTime,
            }))
            .Where(one => File.Exists(one.Program)).OrderByDescending(one => one.Made)
            .Select(one => one.Program).FirstOrDefault() ?? "";
    }

    static bool IsDiscord(string key) { return NameIn(key).StartsWith("discord", StringComparison.OrdinalIgnoreCase); }
    static string NameIn(string key) { return Path.GetFileNameWithoutExtension(key.Substring(key.LastIndexOf('#') + 1)); }

    // After a crash the microphone can stay marked as used.
    static bool IsOpen(string key)
    {
        var open = System.Diagnostics.Process.GetProcessesByName(NameIn(key));
        foreach (var process in open) process.Dispose();
        return open.Length > 0;
    }

    static long Time(RegistryKey key, string name) { return Convert.ToInt64(key.GetValue(name) ?? 0L); }
}
