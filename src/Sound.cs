// The laptop's speakers and headphones: how loud the one in use is, which ones there are, and switching between them.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

static class Sound
{
    const int Playing = 0, Recording = 1, InUse = 1; // sound going out, sound coming in, and devices that are connected

    public static IAudioEndpointVolume Volume() { return Part<IAudioEndpointVolume>(Playing); }
    public static IAudioEndpointVolume Microphone() { return Part<IAudioEndpointVolume>(Recording); }
    public static T PartOfSpeaker<T>() { return Part<T>(Playing); }

    static T Part<T>(int direction)
    {
        IMMDevice device;
        object part;
        Marshal.ThrowExceptionForHR(Devices().GetDefaultAudioEndpoint(direction, 1, out device));
        var id = typeof(T).GUID;
        Marshal.ThrowExceptionForHR(device.Activate(ref id, 23, IntPtr.Zero, out part));
        return (T)part;
    }

    // Every connected output as { id, name, on }.
    public static List<Dictionary<string, object>> Outputs()
    {
        var found = new List<Dictionary<string, object>>();
        IMMDeviceCollection all;
        IMMDevice device;
        int count;
        string current = "";
        if (Devices().GetDefaultAudioEndpoint(Playing, 1, out device) == 0) device.GetId(out current);
        Marshal.ThrowExceptionForHR(Devices().EnumAudioEndpoints(Playing, InUse, out all));
        all.GetCount(out count);
        for (int i = 0; i < count; i++)
        {
            string id;
            all.Item(i, out device);
            device.GetId(out id);
            found.Add(new Dictionary<string, object> { { "id", id }, { "name", NameOf(device) }, { "on", id == current } });
        }
        return found;
    }

    // Windows has no documented way to do this. This is the one its own sound settings use, unchanged since Windows 7.
    public static void PlayThrough(string id)
    {
        if (!Outputs().Exists(output => (string)output["id"] == id)) return;
        var policy = (IPolicyConfig)new PolicyConfig();
        for (int role = 0; role < 3; role++) Marshal.ThrowExceptionForHR(policy.SetDefaultEndpoint(id, role)); // system, media and calls
    }

    // The sound driver's part of every paired Bluetooth device, connected or not, by the device it belongs to.
    public static List<KeyValuePair<Guid, BluetoothSound.IControl>> BluetoothParts()
    {
        const int InAndOut = 2, AnyButRemoved = 1 | 2 | 8;
        var found = new List<KeyValuePair<Guid, BluetoothSound.IControl>>();
        IMMDeviceCollection all;
        IMMDevice device;
        int count;
        Marshal.ThrowExceptionForHR(Devices().EnumAudioEndpoints(InAndOut, AnyButRemoved, out all));
        all.GetCount(out count);
        for (int i = 0; i < count; i++)
        {
            all.Item(i, out device);
            var part = DriverPart(device);
            if (part != null) found.Add(new KeyValuePair<Guid, BluetoothSound.IControl>(ContainerOf(device), part));
        }
        return found;
    }

    // Null when the sound doesn't go over Bluetooth.
    static BluetoothSound.IControl DriverPart(IMMDevice device)
    {
        object made;
        IConnector connector;
        IMMDevice driver;
        string id;
        var topology = typeof(IDeviceTopology).GUID;
        var control = typeof(BluetoothSound.IControl).GUID;
        if (device.Activate(ref topology, 23, IntPtr.Zero, out made) != 0) return null;
        if (((IDeviceTopology)made).GetConnector(0, out connector) != 0 || connector.GetDeviceIdConnectedTo(out id) != 0) return null;
        if (id == null || id.IndexOf(@"\?\bth", StringComparison.OrdinalIgnoreCase) < 0) return null;
        if (Devices().GetDevice(id, out driver) != 0 || driver.Activate(ref control, 23, IntPtr.Zero, out made) != 0) return null;
        return (BluetoothSound.IControl)made;
    }

    static Guid ContainerOf(IMMDevice device)
    {
        IPropertyStore store;
        PropertyValue value;
        var container = new PropertyKey { Group = new Guid("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c"), Number = 2 };
        if (device.OpenPropertyStore(0, out store) != 0 || store.GetValue(ref container, out value) != 0) return Guid.Empty;
        var id = value.Type == 72 ? (Guid)Marshal.PtrToStructure(value.Pointer, typeof(Guid)) : Guid.Empty;
        PropVariantClear(ref value);
        return id;
    }

    static IMMDeviceEnumerator Devices() { return (IMMDeviceEnumerator)new MMDeviceEnumerator(); }

    static string NameOf(IMMDevice device)
    {
        IPropertyStore store;
        PropertyValue value;
        var friendlyName = new PropertyKey { Group = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), Number = 14 };
        if (device.OpenPropertyStore(0, out store) != 0 || store.GetValue(ref friendlyName, out value) != 0) return "Sound output";
        string name = value.Type == 31 ? Marshal.PtrToStringUni(value.Pointer) : "Sound output";
        PropVariantClear(ref value);
        return name;
    }

    [StructLayout(LayoutKind.Sequential)] struct PropertyKey { public Guid Group; public int Number; }
    [StructLayout(LayoutKind.Sequential)]
    struct PropertyValue { public short Type, A, B, C; public IntPtr Pointer, More; }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropertyValue value);

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }
    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")] class PolicyConfig { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, int state, out IMMDeviceCollection all);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
    }

    [ComImport, Guid("2A07407E-6497-4A18-9787-32F79BD0D98F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDeviceTopology
    {
        [PreserveSig] int GetConnectorCount(out int count);
        [PreserveSig] int GetConnector(int index, out IConnector connector);
    }

    // Only the last one is used. The others hold its place in the list.
    [ComImport, Guid("9c2c4058-23f5-41de-877a-df3af236a09e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IConnector
    {
        [PreserveSig] int GetConnectorType();
        [PreserveSig] int GetDataFlow();
        [PreserveSig] int ConnectTo();
        [PreserveSig] int Disconnect();
        [PreserveSig] int IsConnected();
        [PreserveSig] int GetConnectedTo();
        [PreserveSig] int GetConnectorIdConnectedTo();
        [PreserveSig] int GetDeviceIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int Item(int index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid id, int context, IntPtr nothing, [MarshalAs(UnmanagedType.IUnknown)] out object made);
        [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetAt(int index, out PropertyKey key);
        [PreserveSig] int GetValue(ref PropertyKey key, out PropertyValue value);
    }

    // Only the last one is used. The others hold its place in the list.
    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig
    {
        [PreserveSig] int GetMixFormat();
        [PreserveSig] int GetDeviceFormat();
        [PreserveSig] int ResetDeviceFormat();
        [PreserveSig] int SetDeviceFormat();
        [PreserveSig] int GetProcessingPeriod();
        [PreserveSig] int SetProcessingPeriod();
        [PreserveSig] int GetShareMode();
        [PreserveSig] int SetShareMode();
        [PreserveSig] int GetPropertyValue();
        [PreserveSig] int SetPropertyValue();
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
    }
}

[ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioEndpointVolume
{
    [PreserveSig] int RegisterControlChangeNotify(IntPtr n);
    [PreserveSig] int UnregisterControlChangeNotify(IntPtr n);
    [PreserveSig] int GetChannelCount(out uint n);
    [PreserveSig] int SetMasterVolumeLevel(float db, ref Guid by);
    [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid by);
    [PreserveSig] int GetMasterVolumeLevel(out float db);
    [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
    [PreserveSig] int SetChannelVolumeLevel(uint n, float db, ref Guid by);
    [PreserveSig] int SetChannelVolumeLevelScalar(uint n, float level, ref Guid by);
    [PreserveSig] int GetChannelVolumeLevel(uint n, out float db);
    [PreserveSig] int GetChannelVolumeLevelScalar(uint n, out float level);
    [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool on, ref Guid by);
    [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool on);
}
