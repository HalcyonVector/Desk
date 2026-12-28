// Laptop controls asked for in the search bar: volume, brightness, Wi-Fi, Bluetooth, lock and sleep.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Windows.Devices.Radios;
using Windows.Foundation;

static class LaptopControls
{
    // what: volume, mute, brightness, wifi, bluetooth, lock or sleep. to: a level, "+10", "-10", "on" or "off", or nothing to only look.
    // Gives { now, was, muted } (muted: whether the sound was off before a volume change), or { error } in plain words.
    public static async Task<object> Set(string what, string to)
    {
        try
        {
            object was = null, now = null, muted = null;
            switch (what)
            {
                case "volume":
                    var v = Sound.Volume();
                    float level; bool quiet;
                    v.GetMasterVolumeLevelScalar(out level); v.GetMute(out quiet);
                    muted = quiet; was = (int)Math.Round(level * 100); now = Next((int)was, to);
                    var none = Guid.Empty;
                    if (to != null) { Marshal.ThrowExceptionForHR(v.SetMasterVolumeLevelScalar((int)now / 100f, ref none)); if (quiet && (int)now > 0) v.SetMute(false, ref none); }
                    break;
                case "mute":
                    var m = Sound.Volume(); bool on; m.GetMute(out on);
                    was = on ? "on" : "off"; now = to ?? was;
                    var no = Guid.Empty;
                    if (to != null) Marshal.ThrowExceptionForHR(m.SetMute(to == "on", ref no));
                    break;
                case "brightness":
                    was = await Task.Run(() => Light(null)); now = Next((int)was, to);
                    if (to != null) { int want = (int)now; await Task.Run(() => Light(want)); }
                    break;
                case "wifi":
                case "bluetooth":
                    if (await Wait(Radio.RequestAccessAsync()) != RadioAccessStatus.Allowed) return Sorry("Windows did not allow it");
                    var kind = what == "wifi" ? RadioKind.WiFi : RadioKind.Bluetooth;
                    var radio = (await Wait(Radio.GetRadiosAsync())).FirstOrDefault(r => r.Kind == kind && r.State != RadioState.Disabled);
                    if (radio == null) return Sorry(what == "wifi" ? "No Wi-Fi was found" : "No Bluetooth was found");
                    was = radio.State == RadioState.On ? "on" : "off"; now = to ?? was;
                    if (to != null && !was.Equals(now) && await Wait(radio.SetStateAsync(to == "on" ? RadioState.On : RadioState.Off)) != RadioAccessStatus.Allowed) return Sorry("Windows did not allow it");
                    break;
                case "lock":
                    if (!LockWorkStation()) return Sorry("Windows did not lock");
                    break;
                case "sleep":
                    // Answers first, so the page is not left waiting while the laptop sleeps.
                    var soon = new Timer { Interval = 1200 };
                    soon.Tick += delegate { soon.Dispose(); Sleep(); };
                    soon.Start();
                    break;
            }
            return new Dictionary<string, object> { { "was", was }, { "now", now }, { "muted", muted } };
        }
        catch (Exception x)
        {
            Program.Log("control " + what + ": " + x.Message);
            return Sorry(what == "brightness" ? "This screen's brightness can't be changed from here" : "Windows did not allow it");
        }
    }

    public static bool ReadVolume(out int level, out bool muted)
    {
        level = 0;
        muted = false;
        try
        {
            float loud;
            var speaker = Sound.Volume();
            speaker.GetMasterVolumeLevelScalar(out loud);
            speaker.GetMute(out muted);
            level = (int)Math.Round(loud * 100);
            return true;
        }
        catch (COMException) { return false; } // no speakers
    }

    static object Sorry(string why) { return new Dictionary<string, object> { { "error", why } }; }

    static int Next(int was, string to)
    {
        if (to == null) return was;
        int n = int.Parse(to.TrimStart('+'));
        return Math.Max(0, Math.Min(100, to[0] == '+' || to[0] == '-' ? was + n : n));
    }

    // The built-in compiler can't await Windows' operations by itself.
    public static Task<T> Wait<T>(IAsyncOperation<T> work)
    {
        var done = new TaskCompletionSource<T>();
        work.Completed = delegate(IAsyncOperation<T> w, AsyncStatus s) { if (s == AsyncStatus.Completed) done.TrySetResult(w.GetResults()); else done.TrySetException(w.ErrorCode ?? new OperationCanceledException()); };
        return done.Task;
    }

    static int Light(int? to)
    {
        using (var look = new ManagementObjectSearcher("root\\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness WHERE Active=TRUE"))
        {
            int was = look.Get().Cast<ManagementObject>().Select(o => Convert.ToInt32(o["CurrentBrightness"])).First();
            if (to != null)
                using (var set = new ManagementObjectSearcher("root\\WMI", "SELECT * FROM WmiMonitorBrightnessMethods WHERE Active=TRUE"))
                    foreach (ManagementObject o in set.Get()) o.InvokeMethod("WmiSetBrightness", new object[] { 1u, (byte)to.Value });
            return was;
        }
    }

    [DllImport("user32.dll")] static extern bool LockWorkStation();
    [DllImport("powrprof.dll")] static extern bool GetPwrCapabilities([Out] byte[] all);
    [DllImport("user32.dll")] static extern IntPtr DefWindowProcW(IntPtr h, int m, IntPtr w, IntPtr l);

    // Newer laptops have no classic sleep, and asking for it can hibernate them. They go to sleep when the screen turns off.
    static void Sleep()
    {
        var can = new byte[128];
        bool classic = GetPwrCapabilities(can) && can[5] != 0;
        if (classic) { if (!Application.SetSuspendState(PowerState.Suspend, false, false)) Program.Log("sleep was refused"); return; }
        using (var hidden = new Control()) DefWindowProcW(hidden.Handle, 0x112, (IntPtr)0xF170, (IntPtr)2);
    }
}
