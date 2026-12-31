// Finds connected Bluetooth devices that are running low, such as headphones or a mouse.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.Devices.Enumeration;

class DeviceReading
{
    public string Id, Name;
    public int Percent;
}

static class DeviceWatch
{
    const string Level = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2"; // DEVPKEY_Bluetooth_Battery
    const string Connected = "{83DA6326-97A6-4088-9453-A1923F573B29} 15"; // DEVPKEY_Device_IsConnected
    const string Container = "System.Devices.ContainerId"; // the same for every part of one device
    const int Low = 20, Recovered = 35;
    static readonly TimeSpan Again = TimeSpan.FromHours(12);

    // Windows keeps the last level of a device that is away, so only connected ones count.
    public static async Task<List<DeviceReading>> Now()
    {
        var parts = await LaptopControls.Wait(DeviceInformation.FindAllAsync(
            "System.Devices.DeviceInstanceId:~<\"BTH\"", new[] { Level, Connected, Container }, DeviceInformationKind.Device)).ConfigureAwait(false);
        return parts
            .Where(part => Detail(part, Container) is Guid)
            .GroupBy(part => (Guid)Detail(part, Container))
            .Where(device => device.Any(part => Equals(Detail(part, Connected), true)))
            .Select(device => new { device, level = device.Select(part => Detail(part, Level)).FirstOrDefault(value => value is byte) })
            .Where(one => one.level != null)
            .Select(one => new DeviceReading { Id = one.device.Key.ToString(), Name = NameOf(one.device), Percent = (byte)one.level })
            .ToList();
    }

    // The device itself has the name you know. Its other parts are called things like "Avrcp Transport".
    static string NameOf(IEnumerable<DeviceInformation> parts)
    {
        var itself = parts.FirstOrDefault(part => part.Id.IndexOf(@"\DEV_", StringComparison.OrdinalIgnoreCase) >= 0);
        return (itself ?? parts.First()).Name.Trim();
    }

    static object Detail(DeviceInformation part, string name)
    {
        object value;
        return part.Properties.TryGetValue(name, out value) ? value : null;
    }

    public static IEnumerable<DeskAlert> Look(List<DeviceReading> devices, AlertMemory memory, DateTime now)
    {
        foreach (var device in devices)
        {
            string key = "device " + device.Id;
            if (device.Percent >= Recovered) memory.Forget(key);
            if (device.Percent > Low || !memory.IsNews(key, Again, now)) continue;
            yield return new DeskAlert
            {
                Kind = "devices", Title = device.Name + " at " + device.Percent + "%", Note = "Its battery is running low",
                Glyph = "\uE702", Opens = "ms-settings:bluetooth", Warning = true,
            };
        }
    }
}
