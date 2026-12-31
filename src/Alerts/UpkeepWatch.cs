// The slow ones: a drive that is almost full, and a Windows update waiting for a restart.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

class DriveReading
{
    public string Name; // such as "C:"
    public long Free, Total;
}

static class UpkeepWatch
{
    const long GB = 1L << 30;
    const long Low = 10 * GB, Recovered = 15 * GB;
    const long Small = 30 * GB; // recovery partitions and such are always nearly full
    const string Waiting = @"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired";
    static readonly TimeSpan SpaceAgain = TimeSpan.FromDays(7), RestartAgain = TimeSpan.FromDays(3);

    public static List<DriveReading> Drives()
    {
        return DriveInfo.GetDrives()
            .Where(drive => drive.DriveType == DriveType.Fixed && drive.IsReady)
            .Select(drive => new DriveReading { Name = drive.Name.TrimEnd('\\'), Free = drive.AvailableFreeSpace, Total = drive.TotalSize })
            .ToList();
    }

    public static bool RestartWaiting()
    {
        using (var local = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
        using (var key = local.OpenSubKey(Waiting)) return key != null;
    }

    public static IEnumerable<DeskAlert> Space(List<DriveReading> drives, AlertMemory memory, DateTime now)
    {
        foreach (var drive in drives.Where(one => one.Total >= Small))
        {
            string key = "space " + drive.Name;
            if (drive.Free >= Recovered) memory.Forget(key);
            if (drive.Free >= Low || !memory.IsNews(key, SpaceAgain, now)) continue;
            yield return new DeskAlert
            {
                Kind = "storage", Title = drive.Name + " is almost full", Note = ((double)drive.Free / GB).ToString("0.#") + " GB left",
                Glyph = "\uEDA2", Opens = "ms-settings:storagesense", Warning = true,
            };
        }
    }

    public static DeskAlert Restart(bool waiting, AlertMemory memory, DateTime now)
    {
        if (!waiting) memory.Forget("restart");
        if (!waiting || !memory.IsNews("restart", RestartAgain, now)) return null;
        return new DeskAlert
        {
            Kind = "restart", Title = "Windows wants to restart", Note = "To finish an update, when it suits you",
            Glyph = "\uE777", Opens = "ms-settings:windowsupdate",
        };
    }
}
