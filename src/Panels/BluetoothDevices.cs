// Paired Bluetooth devices, and connecting or disconnecting the ones that play sound.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;

static class BluetoothDevices
{
    const string Container = "System.Devices.Aep.ContainerId"; // the same for every part of one device
    const string Connected = "System.Devices.Aep.IsConnected";
    const string Category = "System.Devices.Aep.Category";

    // Each as { id, name, kind, on, sound }. Windows lets programs connect only devices that play sound.
    public static async Task<object> List()
    {
        try
        {
            var details = new[] { Container, Connected, Category };
            var usual = BluetoothDevice.GetDeviceSelectorFromPairingState(true);
            var newer = BluetoothLEDevice.GetDeviceSelectorFromPairingState(true); // such as mice, on a list of their own
            var found = (await LaptopControls.Wait(DeviceInformation.FindAllAsync(usual, details))).ToList();
            found.AddRange(await LaptopControls.Wait(DeviceInformation.FindAllAsync(newer, details)));
            var sound = await Task.Run(delegate { return BluetoothSound.Devices(); });
            return found
                .Where(device => !string.IsNullOrWhiteSpace(device.Name) && Detail(device, Container) is Guid)
                .GroupBy(device => (Guid)Detail(device, Container))
                .Select(parts => new
                {
                    Id = parts.Key,
                    Name = parts.First().Name.Trim(),
                    Kind = string.Join(" ", parts.SelectMany(part => Detail(part, Category) as string[] ?? new string[0])),
                    On = parts.Any(part => Equals(Detail(part, Connected), true)),
                })
                .OrderByDescending(device => device.On).ThenByDescending(device => sound.Contains(device.Id)).ThenBy(device => device.Name)
                .Select(device => new Dictionary<string, object>
                {
                    { "id", device.Id.ToString() }, { "name", device.Name }, { "kind", device.Kind },
                    { "on", device.On }, { "sound", sound.Contains(device.Id) },
                })
                .ToArray();
        }
        catch (Exception problem)
        {
            Program.Log("bluetooth list " + problem.Message);
            return new object[0];
        }
    }

    static object Detail(DeviceInformation device, string name)
    {
        object value;
        return device.Properties.TryGetValue(name, out value) ? value : null;
    }
}
