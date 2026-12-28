// Wi-Fi networks in range that Windows already knows the password for, and switching to one of them.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

static class WifiNetworks
{
    const int EntrySize = 628; // one WLAN_AVAILABLE_NETWORK
    const int NameLength = 512, Ssid = 516, SignalAt = 604, SecureAt = 608, FlagsAt = 620; // places inside it
    const int Connected = 1;

    // { saved: [{ name, signal, secure, on }], others: how many more are in range }, or { error } when Windows won't tell.
    public static object List()
    {
        try
        {
            return WithAdapter(delegate(IntPtr wlan, Guid adapter)
            {
                WlanScan(wlan, ref adapter, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero); // found in time for the next look
                IntPtr list;
                Check(WlanGetAvailableNetworkList(wlan, ref adapter, 0, IntPtr.Zero, out list));
                try { return Read(list); }
                finally { WlanFreeMemory(list); }
            });
        }
        catch (Exception problem)
        {
            Program.Log("wifi networks " + problem.Message);
            return new Dictionary<string, object> { { "error", true } }; // such as when location is off in Windows
        }
    }

    static object Read(IntPtr list)
    {
        var saved = new Dictionary<string, Dictionary<string, object>>();
        var others = new HashSet<string>();
        int count = Marshal.ReadInt32(list);
        for (int i = 0; i < count; i++)
        {
            IntPtr entry = list + 8 + i * EntrySize;
            string profile = Marshal.PtrToStringUni(entry);
            if (profile.Length == 0)
            {
                var name = new byte[Math.Min(32, Marshal.ReadInt32(entry, NameLength))];
                Marshal.Copy(entry + Ssid, name, 0, name.Length);
                if (name.Length > 0) others.Add(Encoding.UTF8.GetString(name));
                continue;
            }
            bool on = (Marshal.ReadInt32(entry, FlagsAt) & Connected) != 0;
            if (saved.ContainsKey(profile) && !on) continue;
            saved[profile] = new Dictionary<string, object>
            {
                { "name", profile },
                { "signal", Marshal.ReadInt32(entry, SignalAt) },
                { "secure", Marshal.ReadInt32(entry, SecureAt) != 0 },
                { "on", on },
            };
        }
        var sorted = saved.Values.OrderByDescending(network => (bool)network["on"]).ThenByDescending(network => (int)network["signal"]);
        return new Dictionary<string, object> { { "saved", sorted.ToArray() }, { "others", others.Count(name => !saved.ContainsKey(name)) } };
    }

    // Only asks Windows to connect. Whether it worked shows in the name of the network in use.
    public static void Join(string profile)
    {
        WithAdapter<object>(delegate(IntPtr wlan, Guid adapter)
        {
            var wanted = new Connection { Profile = profile, NetworkType = 1 };
            Check(WlanConnect(wlan, ref adapter, ref wanted, IntPtr.Zero));
            return null;
        });
    }

    static T WithAdapter<T>(Func<IntPtr, Guid, T> work)
    {
        IntPtr wlan, all;
        uint version;
        Check(WlanOpenHandle(2, IntPtr.Zero, out version, out wlan));
        try
        {
            Check(WlanEnumInterfaces(wlan, IntPtr.Zero, out all));
            try
            {
                if (Marshal.ReadInt32(all) == 0) throw new InvalidOperationException("no Wi-Fi adapter");
                return work(wlan, (Guid)Marshal.PtrToStructure(all + 8, typeof(Guid)));
            }
            finally { WlanFreeMemory(all); }
        }
        finally { WlanCloseHandle(wlan, IntPtr.Zero); }
    }

    static void Check(int code) { if (code != 0) throw new System.ComponentModel.Win32Exception(code); }

    [StructLayout(LayoutKind.Sequential)]
    struct Connection
    {
        public int Mode; // 0: with a saved profile
        [MarshalAs(UnmanagedType.LPWStr)] public string Profile;
        public IntPtr Ssid, Stations;
        public int NetworkType;
        public uint Flags;
    }

    [DllImport("wlanapi.dll")] static extern int WlanOpenHandle(uint version, IntPtr none, out uint used, out IntPtr wlan);
    [DllImport("wlanapi.dll")] static extern int WlanCloseHandle(IntPtr wlan, IntPtr none);
    [DllImport("wlanapi.dll")] static extern int WlanEnumInterfaces(IntPtr wlan, IntPtr none, out IntPtr all);
    [DllImport("wlanapi.dll")]
    static extern int WlanScan(IntPtr wlan, ref Guid adapter, IntPtr ssid, IntPtr extra, IntPtr none);
    [DllImport("wlanapi.dll")]
    static extern int WlanGetAvailableNetworkList(IntPtr wlan, ref Guid adapter, uint flags, IntPtr none, out IntPtr list);
    [DllImport("wlanapi.dll")]
    static extern int WlanConnect(IntPtr wlan, ref Guid adapter, ref Connection wanted, IntPtr none);
    [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(IntPtr memory);
}
