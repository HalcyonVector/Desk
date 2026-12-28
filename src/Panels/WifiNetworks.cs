// Wi-Fi networks in range, and connecting to one of them: with the password Windows has saved, or with a new one.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Threading;

static class WifiNetworks
{
    const int EntrySize = 628; // one WLAN_AVAILABLE_NETWORK
    const int NameLength = 512, SsidAt = 516, SignalAt = 604, SecureAt = 608, LoginAt = 612, FlagsAt = 620; // places inside it
    const int Connected = 1; // in the flags, and also as the state of a connection
    const int Open = 1, Wpa2Password = 7, Wpa3Password = 9, OpenEncrypted = 10; // DOT11_AUTH_ALGORITHM
    const int CurrentConnection = 7;
    const int PatienceSeconds = 15;

    // { networks: [{ name, signal, secure, on, saved, login }] }, or { error } when Windows won't tell.
    public static object List()
    {
        try
        {
            var all = WithAdapter(delegate(IntPtr wlan, Guid adapter)
            {
                WlanScan(wlan, ref adapter, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero); // found in time for the next look
                return Read(wlan, adapter);
            });
            var sorted = all.OrderByDescending(one => one.On).ThenByDescending(one => one.Saved).ThenByDescending(one => one.Signal);
            return new Dictionary<string, object> { { "networks", sorted.Select(one => one.ForPage()).ToArray() } };
        }
        catch (Exception problem)
        {
            Program.Log("wifi networks " + problem.Message);
            return new Dictionary<string, object> { { "error", true } }; // such as when location is off in Windows
        }
    }

    // Gives whether it is connected in the end. A new network is forgotten again when it isn't, as its password may be wrong.
    public static bool Join(string name, string password)
    {
        try
        {
            return WithAdapter(delegate(IntPtr wlan, Guid adapter)
            {
                var network = Read(wlan, adapter).FirstOrDefault(one => one.Name == name);
                if (network == null || network.Login == "account") return false;
                if (!network.Saved) Save(wlan, adapter, ProfileFor(network, password));
                bool joined = false;
                try { joined = Connect(wlan, adapter, name); }
                finally { if (!joined && !network.Saved) WlanDeleteProfile(wlan, ref adapter, name, IntPtr.Zero); }
                return joined;
            });
        }
        catch (Exception problem)
        {
            Program.Log("wifi join " + problem.Message);
            return false;
        }
    }

    class Network
    {
        public string Name;
        public int Signal, Auth;
        public bool Secure, On, Saved;

        // What connecting needs: nothing, a password, or an account, which only Windows' own window can ask for.
        public string Login
        {
            get
            {
                if (Saved || !Secure || Auth == Open || Auth == OpenEncrypted) return "none";
                return Auth == Wpa2Password || Auth == Wpa3Password ? "password" : "account";
            }
        }

        public object ForPage()
        {
            return new Dictionary<string, object>
            {
                { "name", Name }, { "signal", Signal }, { "secure", Secure }, { "on", On }, { "saved", Saved }, { "login", Login },
            };
        }
    }

    // A network is listed once for each way to use it, so the entry in use wins, then the saved one, then the strongest.
    static List<Network> Read(IntPtr wlan, Guid adapter)
    {
        IntPtr list;
        Check(WlanGetAvailableNetworkList(wlan, ref adapter, 0, IntPtr.Zero, out list));
        try
        {
            return Enumerable.Range(0, Marshal.ReadInt32(list))
                .Select(i => ReadOne(list + 8 + i * EntrySize))
                .Where(one => one.Name.Length > 0)
                .GroupBy(one => one.Name)
                .Select(same => same.OrderByDescending(one => one.On).ThenByDescending(one => one.Saved).ThenByDescending(one => one.Signal).First())
                .ToList();
        }
        finally { WlanFreeMemory(list); }
    }

    static Network ReadOne(IntPtr entry)
    {
        string profile = Marshal.PtrToStringUni(entry);
        var ssid = new byte[Math.Min(32, Marshal.ReadInt32(entry, NameLength))];
        Marshal.Copy(entry + SsidAt, ssid, 0, ssid.Length);
        return new Network
        {
            Name = profile.Length > 0 ? profile : Encoding.UTF8.GetString(ssid),
            Saved = profile.Length > 0,
            Signal = Marshal.ReadInt32(entry, SignalAt),
            Secure = Marshal.ReadInt32(entry, SecureAt) != 0,
            Auth = Marshal.ReadInt32(entry, LoginAt),
            On = (Marshal.ReadInt32(entry, FlagsAt) & Connected) != 0,
        };
    }

    /* ---------- connecting ---------- */

    static string ProfileFor(Network network, string password)
    {
        string login = "open", cipher = "none", key = "";
        if (network.Auth == OpenEncrypted) { login = "OWE"; cipher = "AES"; }
        if (network.Login == "password")
        {
            login = network.Auth == Wpa3Password ? "WPA3SAE" : "WPA2PSK";
            cipher = "AES";
            key = "<sharedKey><keyType>passPhrase</keyType><protected>false</protected><keyMaterial>"
                + SecurityElement.Escape(password) + "</keyMaterial></sharedKey>";
        }
        string name = SecurityElement.Escape(network.Name);
        return "<?xml version=\"1.0\"?><WLANProfile xmlns=\"http://www.microsoft.com/networking/WLAN/profile/v1\">"
            + "<name>" + name + "</name><SSIDConfig><SSID><name>" + name + "</name></SSID></SSIDConfig>"
            + "<connectionType>ESS</connectionType><connectionMode>auto</connectionMode>"
            + "<MSM><security><authEncryption><authentication>" + login + "</authentication><encryption>" + cipher
            + "</encryption><useOneX>false</useOneX></authEncryption>" + key + "</security></MSM></WLANProfile>";
    }

    static void Save(IntPtr wlan, Guid adapter, string profile)
    {
        int reason;
        const int ForThisUser = 2;
        Check(WlanSetProfile(wlan, ref adapter, ForThisUser, profile, null, false, IntPtr.Zero, out reason));
    }

    static bool Connect(IntPtr wlan, Guid adapter, string profile)
    {
        var wanted = new Connection { Profile = profile, NetworkType = 1 };
        Check(WlanConnect(wlan, ref adapter, ref wanted, IntPtr.Zero));
        for (int i = 0; i < PatienceSeconds * 2; i++)
        {
            Thread.Sleep(500);
            if (InUse(wlan, adapter) == profile) return true;
        }
        return false;
    }

    static string InUse(IntPtr wlan, Guid adapter)
    {
        int size;
        IntPtr now;
        if (WlanQueryInterface(wlan, ref adapter, CurrentConnection, IntPtr.Zero, out size, out now, IntPtr.Zero) != 0) return "";
        try { return Marshal.ReadInt32(now) == Connected ? Marshal.PtrToStringUni(now + 8) : ""; }
        finally { WlanFreeMemory(now); }
    }

    /* ---------- Windows ---------- */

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
    [DllImport("wlanapi.dll")]
    static extern int WlanQueryInterface(IntPtr wlan, ref Guid adapter, int what, IntPtr none, out int size, out IntPtr data, IntPtr type);
    [DllImport("wlanapi.dll", CharSet = CharSet.Unicode)]
    static extern int WlanSetProfile(IntPtr wlan, ref Guid adapter, uint flags, string profile, string access, bool replace, IntPtr none, out int reason);
    [DllImport("wlanapi.dll", CharSet = CharSet.Unicode)]
    static extern int WlanDeleteProfile(IntPtr wlan, ref Guid adapter, string name, IntPtr none);
    [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(IntPtr memory);
}
