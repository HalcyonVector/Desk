// Shows a drawn picture as a window with soft, see-through edges, at the bottom middle of the screen.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

class LayeredSurface : IDisposable
{
    readonly IntPtr window;
    readonly IntPtr memory = CreateCompatibleDC(IntPtr.Zero);
    IntPtr picture, before;
    Bitmap drawing; // the same pixels as picture, so nothing is copied for each frame
    Graphics canvas;
    Size size;

    public LayeredSurface(IntPtr window) { this.window = window; }

    // An empty canvas to draw the next picture on.
    public Graphics Canvas(Size wanted)
    {
        if (wanted != size) Resize(wanted);
        canvas.Clear(Color.Transparent);
        return canvas;
    }

    void Resize(Size wanted)
    {
        var format = new BitmapFormat { Size = 40, Width = wanted.Width, Height = -wanted.Height, Planes = 1, Bits = 32 };
        IntPtr pixels, next = CreateDIBSection(IntPtr.Zero, ref format, 0, out pixels, IntPtr.Zero, 0);
        if (next == IntPtr.Zero) throw new OutOfMemoryException("no room for the dock's picture");
        IntPtr old = SelectObject(memory, next);
        if (picture == IntPtr.Zero) before = old;
        else Forget();
        picture = next;
        size = wanted;
        drawing = new Bitmap(size.Width, size.Height, size.Width * 4, PixelFormat.Format32bppPArgb, pixels);
        canvas = Graphics.FromImage(drawing);
    }

    void Forget()
    {
        canvas.Dispose();
        drawing.Dispose();
        Native.DeleteObject(picture);
    }

    // cut: how many pixels are below the edge of the screen. They are left out, so no second screen shows them.
    public void Show(Rectangle screen, int cut)
    {
        if (picture == IntPtr.Zero) return;
        canvas.Flush();
        var from = new Native.POINT();
        var to = new Native.POINT { X = screen.X + (screen.Width - size.Width) / 2, Y = screen.Bottom - size.Height + cut };
        var part = new Native.SIZE { cx = size.Width, cy = Math.Max(1, size.Height - cut) };
        var blend = new Blend { Alpha = (byte)(cut >= size.Height ? 0 : 255), Format = 1 };
        UpdateLayeredWindow(window, IntPtr.Zero, ref to, ref part, memory, ref from, 0, ref blend, 2);
    }

    public void Dispose()
    {
        if (picture != IntPtr.Zero)
        {
            SelectObject(memory, before);
            Forget();
        }
        DeleteDC(memory);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct BitmapFormat
    {
        public int Size, Width, Height;
        public short Planes, Bits;
        public int Compression, ImageSize, PerMetreX, PerMetreY, Colours, Important, Palette;
    }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] struct Blend { public byte Operation, Flags, Alpha, Format; }
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr like);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr what);
    [DllImport("gdi32.dll")]
    static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapFormat format, int use, out IntPtr pixels, IntPtr section, int offset);
    [DllImport("user32.dll")]
    static extern bool UpdateLayeredWindow(IntPtr window, IntPtr screen, ref Native.POINT to, ref Native.SIZE size,
        IntPtr memory, ref Native.POINT from, int key, ref Blend blend, int flags);
}
