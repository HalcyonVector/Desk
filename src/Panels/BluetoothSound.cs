// Connects and disconnects Bluetooth headphones and speakers, through the switch their sound driver has for it.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

static class BluetoothSound
{
    const int Reconnect = 0, Disconnect = 1; // KSPROPERTY_ONESHOT_...
    static readonly Guid BluetoothAudio = new Guid("7FA06C40-B8F6-4C7E-8556-E8C33A12E54D");

    public static HashSet<Guid> Devices()
    {
        return new HashSet<Guid>(Sound.BluetoothParts().Select(part => part.Key));
    }

    // Only asks. Whether it worked shows in the list of devices. A headset has a part for music and one for calls.
    public static void Switch(Guid device, bool on)
    {
        foreach (var part in Sound.BluetoothParts().Where(one => one.Key == device))
        {
            int size;
            var wanted = new Property { Group = BluetoothAudio, Number = on ? Reconnect : Disconnect, Flags = 1 };
            int result = part.Value.KsProperty(ref wanted, Marshal.SizeOf(typeof(Property)), IntPtr.Zero, 0, out size);
            if (result != 0) Program.Log("bluetooth " + (on ? "connect " : "disconnect ") + "0x" + result.ToString("x"));
        }
    }

    [StructLayout(LayoutKind.Sequential)] public struct Property { public Guid Group; public int Number, Flags; }

    [ComImport, Guid("28F54685-06FD-11D2-B27A-00A0C9223196"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IControl
    {
        [PreserveSig] int KsProperty(ref Property wanted, int length, IntPtr data, int dataLength, out int size);
    }
}
