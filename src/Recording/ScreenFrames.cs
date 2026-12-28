// The pictures of the main screen, as Windows makes them. They stay on the graphics chip all the way to the video.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Media.Core;

class ScreenFrames
{
    const int Buffers = 6, MostWaiting = 2;

    readonly Queue<Direct3D11CaptureFrame> waiting = new Queue<Direct3D11CaptureFrame>();
    readonly AutoResetEvent arrived = new AutoResetEvent(false);
    readonly TimeSpan apart;
    readonly Direct3D11CaptureFramePool pool;
    readonly GraphicsCaptureSession session;
    TimeSpan began, last = TimeSpan.MinValue;

    public readonly uint Width, Height;

    public ScreenFrames(TimeSpan apart)
    {
        this.apart = apart;
        var screen = MainScreen();
        Width = (uint)screen.Size.Width & ~1u; // video needs even sizes
        Height = (uint)screen.Size.Height & ~1u;
        const DirectXPixelFormat Plain = DirectXPixelFormat.B8G8R8A8UIntNormalized;
        pool = Direct3D11CaptureFramePool.CreateFreeThreaded(Chip(), Plain, Buffers, screen.Size);
        pool.FrameArrived += delegate { Take(); };
        session = pool.CreateCaptureSession(screen);
        try { session.IsBorderRequired = false; } // the notch already shows that it is recording
        catch (Exception) { } // Windows 10 always draws its yellow line
    }

    public void Start()
    {
        // Windows stamps its pictures with this same clock.
        began = TimeSpan.FromSeconds((double)Stopwatch.GetTimestamp() / Stopwatch.Frequency);
        session.StartCapture();
    }

    public void Stop()
    {
        session.Dispose();
        arrived.Set();
    }

    void Take()
    {
        var frame = pool.TryGetNextFrame();
        if (frame == null) return;
        lock (waiting)
        {
            bool soon = last != TimeSpan.MinValue && frame.SystemRelativeTime - last < apart - TimeSpan.FromMilliseconds(4);
            if (soon || waiting.Count >= MostWaiting)
            {
                frame.Dispose();
                return;
            }
            last = frame.SystemRelativeTime;
            waiting.Enqueue(frame);
        }
        arrived.Set();
    }

    // Waits for the next picture. A still screen has none, and the video then simply holds the last one.
    public MediaStreamSample Next(ManualResetEvent stopping)
    {
        while (true)
        {
            Direct3D11CaptureFrame frame = null;
            lock (waiting) if (waiting.Count > 0) frame = waiting.Dequeue();
            if (frame != null) return Sample(frame);
            if (stopping.WaitOne(0)) return null;
            WaitHandle.WaitAny(new WaitHandle[] { arrived, stopping });
        }
    }

    MediaStreamSample Sample(Direct3D11CaptureFrame frame)
    {
        var at = frame.SystemRelativeTime - began;
        var sample = MediaStreamSample.CreateFromDirect3D11Surface(frame.Surface, at < TimeSpan.Zero ? TimeSpan.Zero : at);
        sample.Processed += delegate { frame.Dispose(); }; // only now may Windows draw over it
        return sample;
    }

    static GraphicsCaptureItem MainScreen()
    {
        var maker = (ICaptureItemMaker)WindowsRuntimeMarshal.GetActivationFactory(typeof(GraphicsCaptureItem));
        var wanted = new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
        const int Primary = 1;
        IntPtr made;
        Marshal.ThrowExceptionForHR(maker.CreateForMonitor(MonitorFromWindow(IntPtr.Zero, Primary), ref wanted, out made));
        try { return (GraphicsCaptureItem)Marshal.GetObjectForIUnknown(made); }
        finally { Marshal.Release(made); }
    }

    static IDirect3DDevice Chip()
    {
        const int Hardware = 1, DrawsWindows = 0x20, Video = 0x800, Version = 7;
        IntPtr device, context, inspectable;
        int level;
        Marshal.ThrowExceptionForHR(D3D11CreateDevice(IntPtr.Zero, Hardware, IntPtr.Zero, DrawsWindows | Video,
            IntPtr.Zero, 0, Version, out device, out level, out context));
        try
        {
            // The pictures come in on one thread and are coded on another.
            ((IMultithread)Marshal.GetObjectForIUnknown(device)).SetMultithreadProtected(true);
            IntPtr dxgi;
            var wanted = new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(device, ref wanted, out dxgi));
            int made = CreateDirect3D11DeviceFromDXGIDevice(dxgi, out inspectable);
            Marshal.Release(dxgi);
            Marshal.ThrowExceptionForHR(made);
        }
        finally
        {
            Marshal.Release(context);
            Marshal.Release(device);
        }
        try { return (IDirect3DDevice)Marshal.GetObjectForIUnknown(inspectable); }
        finally { Marshal.Release(inspectable); }
    }

    [ComImport, Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICaptureItemMaker
    {
        [PreserveSig] int CreateForWindow(IntPtr window, ref Guid wanted, out IntPtr made);
        [PreserveSig] int CreateForMonitor(IntPtr monitor, ref Guid wanted, out IntPtr made);
    }

    // The first two are never used. They hold their place in the list.
    [ComImport, Guid("9B7E4E00-342C-4106-A19F-4F2704F689F0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMultithread
    {
        [PreserveSig] void Enter();
        [PreserveSig] void Leave();
        [PreserveSig] bool SetMultithreadProtected(bool on);
    }

    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr window, int otherwise);
    [DllImport("d3d11.dll")]
    static extern int D3D11CreateDevice(IntPtr adapter, int kind, IntPtr software, int flags, IntPtr levels, int count,
        int version, out IntPtr device, out int level, out IntPtr context);
    [DllImport("d3d11.dll")] static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgi, out IntPtr inspectable);
}
