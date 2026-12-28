// Records the screen and the laptop's sound into a video file. It runs as a program of its own, started by Desk,
// so its memory is given back afterwards and a problem with the video can't touch the desktop.
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Media.Core;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;
using Windows.Storage.Streams;

class ScreenRecorder
{
    const uint FramesPerSecond = 30, VideoBits = 10000000, SoundBits = 192000;

    readonly ManualResetEvent stopping = new ManualResetEvent(false);
    ScreenFrames frames;
    SpeakerSound sound;
    VideoStreamDescriptor video;

    // Gives 0 when the file is complete. stopName: an event Desk sets when the recording should end.
    public static int Run(string file, string stopName, int desk)
    {
        int result = 1;
        var work = new Thread(delegate()
        {
            try
            {
                new ScreenRecorder().Record(file, stopName, desk).Wait();
                result = 0;
            }
            catch (Exception problem) { Program.Log("recording " + problem.GetBaseException()); }
        });
        work.SetApartmentState(ApartmentState.MTA); // the frames and samples come in on threads of their own
        work.Start();
        work.Join();
        return result;
    }

    async Task Record(string file, string stopName, int desk)
    {
        var stop = new EventWaitHandle(false, EventResetMode.ManualReset, stopName);
        var owner = Process.GetProcessById(desk);
        frames = new ScreenFrames(TimeSpan.FromSeconds(1.0 / FramesPerSecond));
        sound = new SpeakerSound();
        var source = Source();
        var folder = await LaptopControls.Wait(StorageFolder.GetFolderFromPathAsync(Path.GetDirectoryName(file)));
        var making = folder.CreateFileAsync(Path.GetFileName(file), CreationCollisionOption.FailIfExists);
        var saved = await LaptopControls.Wait(making);
        using (var stream = await LaptopControls.Wait(saved.OpenAsync(FileAccessMode.ReadWrite)))
        {
            var coder = new MediaTranscoder { HardwareAccelerationEnabled = true };
            var ready = await LaptopControls.Wait(coder.PrepareMediaStreamSourceTranscodeAsync(source, stream, Profile()));
            if (!ready.CanTranscode) throw new InvalidOperationException("no video coder: " + ready.FailureReason);
            var done = Finished(ready.TranscodeAsync());
            sound.Start();
            frames.Start();
            EventWaitHandle began; // Desk starts counting now
            if (EventWaitHandle.TryOpenExisting(stopName + ".ready", out began)) began.Set();
            // Also ends when Desk is gone, or nobody could stop it.
            while (!done.IsCompleted && !stop.WaitOne(100)) if (owner.HasExited) break;
            stopping.Set();
            frames.Stop();
            sound.Stop();
            await done;
        }
    }

    MediaStreamSource Source()
    {
        var picture = VideoEncodingProperties.CreateUncompressed(MediaEncodingSubtypes.Bgra8, frames.Width, frames.Height);
        video = new VideoStreamDescriptor(picture);
        var heard = AudioEncodingProperties.CreatePcm(SpeakerSound.Rate, SpeakerSound.Channels, 16);
        var source = new MediaStreamSource(video, new AudioStreamDescriptor(heard)) { BufferTime = TimeSpan.Zero };
        source.Starting += delegate(MediaStreamSource from, MediaStreamSourceStartingEventArgs e)
        {
            e.Request.SetActualStartPosition(TimeSpan.Zero);
        };
        source.SampleRequested += delegate(MediaStreamSource from, MediaStreamSourceSampleRequestedEventArgs e)
        {
            Give(e.Request);
        };
        return source;
    }

    MediaEncodingProfile Profile()
    {
        var profile = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p);
        profile.Video.Width = frames.Width;
        profile.Video.Height = frames.Height;
        profile.Video.Bitrate = VideoBits;
        profile.Video.FrameRate.Numerator = FramesPerSecond;
        profile.Video.FrameRate.Denominator = 1;
        profile.Audio = AudioEncodingProperties.CreateAac(SpeakerSound.Rate, SpeakerSound.Channels, SoundBits);
        return profile;
    }

    // The coder asks for the next picture or piece of sound. No sample at all means the end.
    void Give(MediaStreamSourceSampleRequest request)
    {
        var later = request.GetDeferral();
        Task.Run(delegate
        {
            try
            {
                request.Sample = request.StreamDescriptor == video ? frames.Next(stopping) : sound.Next(stopping);
            }
            catch (Exception problem) { Program.Log("recording sample " + problem); }
            finally { later.Complete(); }
        });
    }

    static Task Finished(IAsyncActionWithProgress<double> work)
    {
        var done = new TaskCompletionSource<bool>();
        work.Completed = delegate(IAsyncActionWithProgress<double> action, AsyncStatus status)
        {
            if (status == AsyncStatus.Completed) done.TrySetResult(true);
            else done.TrySetException(action.ErrorCode ?? new OperationCanceledException());
        };
        return done.Task;
    }
}
