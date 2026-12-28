// How loud each app is, as in Windows' own volume mixer. Everything is looked up again each time, so no
// sound objects are kept while the mixer is closed.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

class SoundLevel
{
    public string Key, Name; // the key is the app's path, or one of the names in AppSounds
    public float Level;
    public bool Muted, Playing;
}

static class AppSounds
{
    public const string Everything = "everything", Microphone = "microphone", Windows = "windows";
    const int Active = 1, Expired = 2;

    // The laptop's own volume, then the microphone when there is one, then every app that has opened a sound.
    public static List<SoundLevel> Read()
    {
        var found = new List<SoundLevel>();
        AddDevice(found, Everything, "All sound", Sound.Volume);
        AddDevice(found, Microphone, "Microphone", Sound.Microphone);
        if (found.Count == 0 || found[0].Key != Everything) return found; // no speakers
        var apps = new Dictionary<string, SoundLevel>();
        ForEach(delegate(string key, ISimpleAudioVolume volume, bool playing)
        {
            float level;
            bool muted;
            volume.GetMasterVolume(out level);
            volume.GetMute(out muted);
            SoundLevel app;
            if (!apps.TryGetValue(key, out app))
            {
                app = new SoundLevel { Key = key, Muted = true };
                app.Name = key == Windows ? "System sounds" : ProgramFinder.NameOf(key);
                apps[key] = app;
                found.Add(app);
            }
            app.Level = Math.Max(app.Level, level);
            app.Muted &= muted; // an app can have several sounds
            app.Playing |= playing;
        });
        return found;
    }

    public static void SetLevel(string key, float level)
    {
        var none = Guid.Empty;
        if (key == Everything)
        {
            var speaker = Sound.Volume();
            Marshal.ThrowExceptionForHR(speaker.SetMasterVolumeLevelScalar(level, ref none));
            if (level > 0) speaker.SetMute(false, ref none);
            return;
        }
        ForEach(delegate(string app, ISimpleAudioVolume volume, bool playing)
        {
            if (app != key) return;
            volume.SetMasterVolume(level, ref none);
            if (level > 0) volume.SetMute(false, ref none);
        });
    }

    public static void Mute(string key, bool on)
    {
        var none = Guid.Empty;
        if (key == Everything) Marshal.ThrowExceptionForHR(Sound.Volume().SetMute(on, ref none));
        else if (key == Microphone) Marshal.ThrowExceptionForHR(Sound.Microphone().SetMute(on, ref none));
        else
            ForEach(delegate(string app, ISimpleAudioVolume volume, bool playing)
            {
                if (app == key) volume.SetMute(on, ref none);
            });
    }

    static void AddDevice(List<SoundLevel> found, string key, string name, Func<IAudioEndpointVolume> open)
    {
        try
        {
            var device = open();
            var one = new SoundLevel { Key = key, Name = name };
            device.GetMasterVolumeLevelScalar(out one.Level);
            device.GetMute(out one.Muted);
            found.Add(one);
        }
        catch (COMException) { } // this laptop has none, or it is unplugged
    }

    static void ForEach(Action<string, ISimpleAudioVolume, bool> look)
    {
        IAudioSessionEnumerator all;
        int count;
        Marshal.ThrowExceptionForHR(Sound.PartOfSpeaker<IAudioSessionManager2>().GetSessionEnumerator(out all));
        all.GetCount(out count);
        for (int i = 0; i < count; i++)
        {
            IAudioSessionControl2 session;
            int state;
            uint process;
            if (all.GetSession(i, out session) != 0 || session.GetState(out state) != 0 || state == Expired) continue;
            session.GetProcessId(out process);
            string key = session.IsSystemSoundsSession() == 0 ? Windows : ProgramFinder.AppOf(process);
            if (key.Length > 0) look(key, (ISimpleAudioVolume)session, state == Active);
        }
    }

    // In all of these, functions without parameters are never used. They hold their place in the list.
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionManager2
    {
        [PreserveSig] int GetAudioSessionControl();
        [PreserveSig] int GetSimpleAudioVolume();
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator all);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetSession(int index, out IAudioSessionControl2 session);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionControl2
    {
        [PreserveSig] int GetState(out int state);
        [PreserveSig] int GetDisplayName();
        [PreserveSig] int SetDisplayName();
        [PreserveSig] int GetIconPath();
        [PreserveSig] int SetIconPath();
        [PreserveSig] int GetGroupingParam();
        [PreserveSig] int SetGroupingParam();
        [PreserveSig] int RegisterAudioSessionNotification();
        [PreserveSig] int UnregisterAudioSessionNotification();
        [PreserveSig] int GetSessionIdentifier();
        [PreserveSig] int GetSessionInstanceIdentifier();
        [PreserveSig] int GetProcessId(out uint process);
        [PreserveSig] int IsSystemSoundsSession(); // 0 when it is
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISimpleAudioVolume
    {
        [PreserveSig] int SetMasterVolume(float level, ref Guid by);
        [PreserveSig] int GetMasterVolume(out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool on, ref Guid by);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool on);
    }
}
