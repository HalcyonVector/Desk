// The one change Desk makes to a folder: the icon named in its hidden desktop.ini.
// What was there before is kept, and goes back exactly as it was.
using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

class FolderChange
{
    const FileAttributes Marks = FileAttributes.ReadOnly | FileAttributes.System; // these make Windows read the desktop.ini
    const int IconSetting = 0x10, Write = 2, ItemChanged = 0x2000, ByPath = 5;

    public string Before { get; set; } // the desktop.ini that was there, or null
    public int FileMarks { get; set; }
    public int FolderMarks { get; set; }
    public string After { get; set; } // the one Desk left
    public string Icon { get; set; }
    public string GitNote { get; set; } // what was added to a code project's list of ignored files

    // For a folder that was copied or moved together with its glass icon.
    public FolderChange ForCopy()
    {
        return new FolderChange { Before = Before, FileMarks = FileMarks, FolderMarks = FolderMarks, After = After, GitNote = GitNote };
    }

    static string Settings(string folder) { return Path.Combine(folder, "desktop.ini"); }

    static string Read(string file) { return File.Exists(file) ? Convert.ToBase64String(File.ReadAllBytes(file)) : null; }

    // Set by you, by Windows or by another program, or by Desk itself in a folder it doesn't know.
    // Many folders have a desktop.ini only for their translated name, and that one is no reason to skip them.
    public static bool HasOwnIcon(string folder)
    {
        return new[] { "IconResource", "IconFile", "CLSID" }.Any(entry => Mentions(folder, entry));
    }

    public static bool IsByDesk(string folder) { return Mentions(folder, GlassFolderIcon.Place); }

    public static bool HasWindowsIcon(string folder) { return Mentions(folder, "imageres.dll"); }

    static bool Mentions(string folder, string words)
    {
        string file = Settings(folder);
        return File.Exists(file) && File.ReadAllText(file, Encoding.Default).IndexOf(words, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    public bool IsTheOneIn(string folder) { return After != null && Read(Settings(folder)) == After; }

    public static FolderChange Remember(string folder)
    {
        string file = Settings(folder);
        return new FolderChange
        {
            Before = Read(file),
            FileMarks = File.Exists(file) ? (int)File.GetAttributes(file) : 0,
            FolderMarks = (int)(File.GetAttributes(folder) & Marks),
        };
    }

    public bool IsInPlace(string folder) { return After != null && File.Exists(Icon) && IsTheOneIn(folder); }

    public void Wear(string folder, string icon)
    {
        GitNote = global::GitNote.Add(folder) ?? GitNote;
        KeepingItsDate(folder, delegate
        {
            var settings = new CustomSettings { Size = Marshal.SizeOf(typeof(CustomSettings)), Mask = IconSetting, IconFile = icon };
            int answer = SHGetSetFolderCustomSettings(ref settings, folder, Write);
            if (answer != 0) Marshal.ThrowExceptionForHR(answer);
        });
        string old = Icon;
        Icon = icon;
        After = Read(Settings(folder));
        Tell(folder);
        if (old != null) File.Delete(old);
    }

    public void Undo(string folder)
    {
        string file = Settings(folder), now = Read(file);
        KeepingItsDate(folder, delegate
        {
            if (now != null && now == After) PutBack(folder, file);
            else if (now != null) TakeOutIcon(file); // changed since by something else, so only Desk's part goes
        });
        global::GitNote.Remove(folder, GitNote);
        Tell(folder);
        if (Icon != null) File.Delete(Icon);
    }

    void PutBack(string folder, string file)
    {
        File.SetAttributes(file, FileAttributes.Normal);
        if (Before == null) File.Delete(file);
        else
        {
            File.WriteAllBytes(file, Convert.FromBase64String(Before));
            File.SetAttributes(file, (FileAttributes)FileMarks);
        }
        File.SetAttributes(folder, File.GetAttributes(folder) & ~Marks | (FileAttributes)FolderMarks);
    }

    void TakeOutIcon(string file)
    {
        if (Icon == null) return;
        var marks = File.GetAttributes(file);
        string text;
        Encoding encoding;
        using (var reader = new StreamReader(file, Encoding.Default, true))
        {
            text = reader.ReadToEnd();
            encoding = reader.CurrentEncoding;
        }
        string earlier = EarlierIcon();
        var lines = text.Split(new[] { "\r\n" }, StringSplitOptions.None).Select(line => IsOurs(line) ? earlier : line);
        var kept = lines.Where(line => line != null);
        File.SetAttributes(file, FileAttributes.Normal);
        File.WriteAllText(file, string.Join("\r\n", kept), encoding);
        File.SetAttributes(file, marks);
    }

    bool IsOurs(string line) { return line.IndexOf(Path.GetFileName(Icon), StringComparison.OrdinalIgnoreCase) >= 0; }

    // The line that gave the folder its icon before, or null.
    string EarlierIcon()
    {
        if (Before == null) return null;
        using (var reader = new StreamReader(new MemoryStream(Convert.FromBase64String(Before)), Encoding.Default, true))
            return reader.ReadToEnd().Split(new[] { "\r\n" }, StringSplitOptions.None)
                .FirstOrDefault(line => line.StartsWith("IconResource", StringComparison.OrdinalIgnoreCase));
    }

    // So a folder doesn't jump to the top of a list sorted by date.
    static void KeepingItsDate(string folder, Action change)
    {
        var date = Directory.GetLastWriteTimeUtc(folder);
        try { change(); }
        finally { SetDate(folder, date); }
    }

    // Asks for nothing but the date, so it also works while another program has the folder open,
    // as is always the case for Videos and the desktop. Directory.SetLastWriteTimeUtc asks for more and is refused.
    static void SetDate(string folder, DateTime date)
    {
        const uint OnlyDetails = 0x100, ShareAll = 7, Existing = 3, Folder = 0x02000000;
        using (var handle = CreateFile(folder, OnlyDetails, ShareAll, IntPtr.Zero, Existing, Folder, IntPtr.Zero))
        {
            long written = date.ToFileTimeUtc();
            if (!handle.IsInvalid) SetFileTime(handle, IntPtr.Zero, IntPtr.Zero, ref written);
        }
    }

    static void Tell(string folder) { SHChangeNotify(ItemChanged, ByPath, folder, IntPtr.Zero); }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct CustomSettings
    {
        public int Size, Mask;
        public IntPtr ViewId;
        public string WebViewTemplate;
        public int WebViewTemplateLength;
        public string WebViewVersion, InfoTip;
        public int InfoTipLength;
        public IntPtr ClassId;
        public int Flags;
        public string IconFile;
        public int IconFileLength, IconIndex;
        public string Logo;
        public int LogoLength;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr security, uint how, uint flags, IntPtr template);
    [DllImport("kernel32.dll")]
    static extern bool SetFileTime(SafeFileHandle file, IntPtr created, IntPtr read, ref long written);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHGetSetFolderCustomSettings(ref CustomSettings settings, string folder, int what);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern void SHChangeNotify(int what, int kind, string path, IntPtr unused);
}
