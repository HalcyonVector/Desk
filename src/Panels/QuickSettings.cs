// The state of everything in Desk's quick settings, read in one go.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Networking.Connectivity;

static class QuickSettings
{
    public static async Task<object> Read()
    {
        var all = new Dictionary<string, object>();
        foreach (string what in new[] { "volume", "mute", "wifi", "bluetooth", "brightness" })
        {
            var state = (Dictionary<string, object>)await LaptopControls.Set(what, null);
            all[what] = state.ContainsKey("now") ? state["now"] : null; // null: this laptop hasn't got it
        }
        all["network"] = Network();
        all["devices"] = (string)all["bluetooth"] == "on" ? await Connected() : new string[0];
        all["laptop"] = Laptop.Read();
        return all;
    }

    // Names of the Bluetooth devices in use. Newer ones, such as mice, are on a list of their own.
    static async Task<string[]> Connected()
    {
        try
        {
            var usual = BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected);
            var newer = BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected);
            var found = (await LaptopControls.Wait(DeviceInformation.FindAllAsync(usual))).ToList();
            found.AddRange(await LaptopControls.Wait(DeviceInformation.FindAllAsync(newer)));
            return found.Select(device => device.Name).Where(name => !string.IsNullOrWhiteSpace(name)).Distinct().ToArray();
        }
        catch (Exception problem)
        {
            Program.Log("bluetooth devices " + problem.Message);
            return new string[0];
        }
    }

    static string Network()
    {
        try
        {
            var connection = NetworkInformation.GetInternetConnectionProfile();
            return connection == null ? "" : connection.ProfileName;
        }
        catch (Exception problem)
        {
            Program.Log("network name " + problem.Message);
            return "";
        }
    }
}
