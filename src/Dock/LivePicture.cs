// A live picture of a window, drawn by Windows itself on top of one of Desk's.
using System;
using System.Drawing;
using System.Runtime.InteropServices;

class LivePicture : IDisposable
{
    IntPtr picture;

    // The window's own size, or empty when Windows has no picture of it.
    public Size Size { get; private set; }
    public bool Usable { get { return Size.Width > 0 && Size.Height > 0; } }

    public LivePicture(IntPtr on, IntPtr of)
    {
        var size = new Native.SIZE();
        if (DwmRegisterThumbnail(on, of, out picture) != 0) picture = IntPtr.Zero;
        else DwmQueryThumbnailSourceSize(picture, out size);
        Size = new Size(size.cx, size.cy);
    }

    public void Place(Rectangle area, float opacity = 1)
    {
        if (!Usable) return;
        var place = new Placing
        {
            What = 0x1 | 0x4 | 0x8, // where, how solid, and that it shows
            To = new Native.RECT { L = area.Left, T = area.Top, R = area.Right, B = area.Bottom },
            Opacity = (byte)(255 * Math.Max(0, Math.Min(1, opacity))),
            Visible = opacity > 0,
        };
        DwmUpdateThumbnailProperties(picture, ref place);
    }

    public void Dispose()
    {
        if (picture != IntPtr.Zero) DwmUnregisterThumbnail(picture);
        picture = IntPtr.Zero;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct Placing
    {
        public int What;
        public Native.RECT To, From;
        public byte Opacity;
        [MarshalAs(UnmanagedType.Bool)] public bool Visible;
        [MarshalAs(UnmanagedType.Bool)] public bool InsideOnly;
    }

    [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(IntPtr on, IntPtr of, out IntPtr picture);
    [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(IntPtr picture);
    [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(IntPtr picture, out Native.SIZE size);
    [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(IntPtr picture, ref Placing how);
}
