// What the laptop is playing, as a steady stream. Windows gives nothing while it is quiet, so silence is added.
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Windows.Media.Core;
using Windows.Storage.Streams;

class SpeakerSound
{
    public const uint Rate = 48000, Channels = 2;
    const int FrameBytes = 4, PieceFrames = 960; // 20 ms at a time
    const int LateFrames = 4800; // quiet for a tenth of a second
    const int Loopback = 0x20000, Convert = unchecked((int)0x80000000), GoodQuality = 0x08000000, SilentFlag = 2;

    readonly byte[] ring = new byte[Rate * FrameBytes * 10]; // ten seconds, far more than the coder ever lags
    readonly object turn = new object();
    readonly Stopwatch clock = new Stopwatch();
    long written, read; // in frames, since the start
    volatile bool stopped;
    Thread listening;

    public void Start()
    {
        clock.Start();
        listening = new Thread(Listen) { IsBackground = true };
        listening.Start();
    }

    public void Stop()
    {
        stopped = true;
        listening.Join();
    }

    void Listen()
    {
        IAudioClient client = null;
        IAudioCaptureClient capture = null;
        try { capture = Open(out client); }
        catch (COMException problem) { Program.Log("recording without sound " + problem.Message); } // no speakers
        while (!stopped)
        {
            if (capture != null && !TakeAll(capture)) capture = null; // the headphones were unplugged
            lock (turn)
            {
                long missing = (long)(clock.Elapsed.TotalSeconds * Rate) - written;
                if (missing > LateFrames) Add(null, (int)Math.Min(missing, Rate));
            }
            Thread.Sleep(8);
        }
        if (client != null) client.Stop();
    }

    static IAudioCaptureClient Open(out IAudioClient client)
    {
        client = Sound.PartOfSpeaker<IAudioClient>();
        var format = new WaveFormat
        {
            Kind = 1, Channels = (short)Channels, Rate = (int)Rate,
            BytesPerSecond = (int)Rate * FrameBytes, FrameBytes = FrameBytes, Bits = 16,
        };
        const long HalfSecond = 5000000;
        int flags = Loopback | Convert | GoodQuality;
        Marshal.ThrowExceptionForHR(client.Initialize(0, flags, HalfSecond, 0, ref format, IntPtr.Zero));
        var wanted = typeof(IAudioCaptureClient).GUID;
        object capture;
        Marshal.ThrowExceptionForHR(client.GetService(ref wanted, out capture));
        Marshal.ThrowExceptionForHR(client.Start());
        return (IAudioCaptureClient)capture;
    }

    bool TakeAll(IAudioCaptureClient capture)
    {
        while (true)
        {
            int count, flags;
            IntPtr data;
            long position, time;
            if (capture.GetNextPacketSize(out count) != 0) return false;
            if (count == 0) return true;
            if (capture.GetBuffer(out data, out count, out flags, out position, out time) != 0) return false;
            byte[] piece = null;
            if ((flags & SilentFlag) == 0)
            {
                piece = new byte[count * FrameBytes];
                Marshal.Copy(data, piece, 0, piece.Length);
            }
            lock (turn) Add(piece, count);
            capture.ReleaseBuffer(count);
        }
    }

    // piece: null for silence
    void Add(byte[] piece, int count)
    {
        for (int done = 0; done < count * FrameBytes;)
        {
            int at = (int)((written * FrameBytes + done) % ring.Length);
            int part = Math.Min(count * FrameBytes - done, ring.Length - at);
            if (piece == null) Array.Clear(ring, at, part);
            else System.Buffer.BlockCopy(piece, done, ring, at, part);
            done += part;
        }
        written += count;
        Monitor.PulseAll(turn);
    }

    public MediaStreamSample Next(ManualResetEvent stopping)
    {
        var piece = new byte[PieceFrames * FrameBytes];
        long at;
        lock (turn)
        {
            while (written - read < PieceFrames)
            {
                if (stopping.WaitOne(0)) return null;
                Monitor.Wait(turn, 50);
            }
            at = read;
            int from = (int)(read * FrameBytes % ring.Length); // the ring holds a whole number of pieces
            System.Buffer.BlockCopy(ring, from, piece, 0, piece.Length);
            read += PieceFrames;
        }
        var time = TimeSpan.FromSeconds((double)at / Rate);
        var writer = new DataWriter();
        writer.WriteBytes(piece);
        var sample = MediaStreamSample.CreateFromBuffer(writer.DetachBuffer(), time);
        sample.Duration = TimeSpan.FromSeconds((double)PieceFrames / Rate);
        return sample;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    struct WaveFormat
    {
        public short Kind, Channels;
        public int Rate, BytesPerSecond;
        public short FrameBytes, Bits, Extra;
    }

    // In both of these, functions without parameters are never used. They hold their place in the list.
    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
        [PreserveSig] int Initialize(int shared, int flags, long buffer, long period, ref WaveFormat format, IntPtr session);
        [PreserveSig] int GetBufferSize();
        [PreserveSig] int GetStreamLatency();
        [PreserveSig] int GetCurrentPadding();
        [PreserveSig] int IsFormatSupported();
        [PreserveSig] int GetMixFormat();
        [PreserveSig] int GetDevicePeriod();
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle();
        [PreserveSig] int GetService(ref Guid wanted, [MarshalAs(UnmanagedType.IUnknown)] out object made);
    }

    [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient
    {
        [PreserveSig] int GetBuffer(out IntPtr data, out int count, out int flags, out long position, out long time);
        [PreserveSig] int ReleaseBuffer(int count);
        [PreserveSig] int GetNextPacketSize(out int count);
    }
}
