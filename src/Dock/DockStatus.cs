// The network, volume and battery signs at the right of the dock, read every few seconds.
using System;
using System.Linq;
using System.Net.NetworkInformation;
using System.Windows.Forms;

class DockStatus
{
    public IntPtr Active; // the window in use
    public string NetworkGlyph = "", VolumeGlyph = "", BatteryGlyph = "";
    public string Tip = "Wi-Fi, volume and battery";
    public bool BatteryLow;
    public bool NewNotices, NoticesOff;

    // Gives true when one of the signs changed.
    public bool Read()
    {
        string before = Summary();
        NetworkGlyph = Network();
        VolumeGlyph = Volume();
        BatteryGlyph = Battery();
        NoticesOff = Notices.TurnedOff;
        NewNotices = !NoticesOff && Notices.AnyNew().Result;
        return before != Summary();
    }

    string Summary() { return NetworkGlyph + VolumeGlyph + BatteryGlyph + Tip + NewNotices + NoticesOff; }

    static string Network()
    {
        var connected = NetworkInterface.GetAllNetworkInterfaces()
            .Where(card => card.OperationalStatus == OperationalStatus.Up && card.GetIPProperties().GatewayAddresses.Count > 0).ToList();
        if (connected.Any(card => card.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)) return "\uE701";
        return connected.Count > 0 ? "\uE839" : "\uF384";
    }

    static string Volume()
    {
        int level;
        bool muted;
        if (!LaptopControls.ReadVolume(out level, out muted) || muted) return "\uE74F";
        return level == 0 ? "\uE992" : level < 34 ? "\uE993" : level < 67 ? "\uE994" : "\uE995";
    }

    string Battery()
    {
        var power = SystemInformation.PowerStatus;
        if ((power.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) != 0) return "";
        int tenth = (int)Math.Round(Math.Max(0, Math.Min(1, power.BatteryLifePercent)) * 10);
        bool charging = power.PowerLineStatus == PowerLineStatus.Online;
        Tip = "Battery " + Math.Round(power.BatteryLifePercent * 100) + (charging ? "%, plugged in" : "%");
        BatteryLow = !charging && power.BatteryLifePercent <= .2f;
        return ((char)((charging ? 0xEBAB : 0xEBA0) + tenth)).ToString();
    }
}
