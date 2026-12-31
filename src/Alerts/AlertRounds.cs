// Looks at the laptop now and then, and shows each alert once the screen is free for it.
// Desk has its own, because Windows' popups don't appear while Windows notifications are off.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

class AlertRounds : IDisposable
{
    static readonly TimeSpan DevicesEvery = TimeSpan.FromMinutes(5), UpkeepEvery = TimeSpan.FromMinutes(30);
    static readonly TimeSpan Settling = TimeSpan.FromSeconds(45); // after starting or waking, before the connection counts

    readonly Timer clock = new Timer { Interval = 10 * 1000 };
    readonly List<DeskAlert> waiting = new List<DeskAlert>();
    readonly BatteryWatch battery = new BatteryWatch(BatteryWatch.Ending);
    readonly InternetWatch internet = new InternetWatch();
    readonly AlertMemory memory;
    readonly Func<DeskAlert, bool> show;
    readonly Control owner;
    DateTime settledAt = DateTime.Now + Settling;
    DateTime devicesAt = DateTime.Now + Settling, upkeepAt = DateTime.Now + Settling;
    bool looking;

    // show gives false while the alert has to wait, such as during a film.
    public AlertRounds(Control owner, AlertMemory memory, Func<DeskAlert, bool> show)
    {
        this.owner = owner;
        this.memory = memory;
        this.show = show;
        clock.Tick += delegate { Round(); };
        clock.Start();
        SystemEvents.PowerModeChanged += OnPower;
    }

    // Comes from another thread.
    void OnPower(object sender, PowerModeChangedEventArgs change)
    {
        if (!owner.IsHandleCreated || owner.IsDisposed) return;
        owner.BeginInvoke((Action)delegate
        {
            if (change.Mode == PowerModes.Resume)
            {
                internet.Rest();
                settledAt = DateTime.Now + Settling;
            }
            if (change.Mode != PowerModes.Suspend) Round();
        });
    }

    async void Round()
    {
        if (looking) return;
        looking = true;
        try
        {
            Add(battery.Look(BatteryReading.Now()));
            if (DateTime.Now > settledAt) await LookAtInternet();
            if (DateTime.Now > devicesAt)
            {
                devicesAt = DateTime.Now + DevicesEvery;
                var devices = memory.IsOn("devices") ? await Task.Run(() => DeviceWatch.Now()) : new List<DeviceReading>();
                foreach (var alert in DeviceWatch.Look(devices, memory, DateTime.Now)) Add(alert);
            }
            if (DateTime.Now > upkeepAt)
            {
                upkeepAt = DateTime.Now + UpkeepEvery;
                await LookAtUpkeep();
            }
        }
        catch (Exception problem) { Program.Log("alerts " + problem.Message); }
        finally { looking = false; }
        ShowWaiting();
    }

    async Task LookAtInternet()
    {
        var state = await Task.Run(() => InternetWatch.Now());
        var alert = internet.Look(state, DateTime.Now);
        if (alert == null) return;
        // Told only when it matters: not when you switched Wi-Fi off, nor that it is back when you never saw it go.
        if (internet.Lost ? await WifiIsOff() : waiting.RemoveAll(one => one.Kind == "internet") > 0)
        {
            internet.Rest();
            return;
        }
        Add(alert);
    }

    static async Task<bool> WifiIsOff()
    {
        var wifi = await LaptopControls.Set("wifi", null) as Dictionary<string, object>;
        object now;
        return wifi != null && wifi.TryGetValue("now", out now) && Equals(now, "off");
    }

    // A switched-off kind isn't looked at, so it isn't marked as shown either.
    async Task LookAtUpkeep()
    {
        if (memory.IsOn("storage"))
        {
            var drives = await Task.Run(() => UpkeepWatch.Drives());
            foreach (var alert in UpkeepWatch.Space(drives, memory, DateTime.Now)) Add(alert);
        }
        if (memory.IsOn("restart")) Add(UpkeepWatch.Restart(UpkeepWatch.RestartWaiting(), memory, DateTime.Now));
    }

    void Add(DeskAlert alert)
    {
        if (alert != null && memory.IsOn(alert.Kind)) waiting.Add(alert);
    }

    void ShowWaiting()
    {
        waiting.RemoveAll(alert => alert.Over() || !memory.IsOn(alert.Kind) || show(alert));
    }

    public void Dispose()
    {
        SystemEvents.PowerModeChanged -= OnPower;
        clock.Dispose();
    }
}
