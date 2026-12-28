using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

// Everything in the Start menu's app list, with its icon.
static class Apps
{
    public static bool Valid(string id)
    {
        return !string.IsNullOrEmpty(id) && id.Length < 400 && id.IndexOfAny(new[] { '"', '\r', '\n', '\0' }) < 0 && !id.Contains("..")
            && id.IndexOf("://", StringComparison.Ordinal) < 0;
    }

    public static List<Dictionary<string, string>> List()
    {
        var list = new List<Dictionary<string, string>>();
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
        foreach (dynamic it in shell.NameSpace("shell:AppsFolder").Items())
        {
            string name = it.Name, id = it.Path;
            if (!Valid(id) || System.Text.RegularExpressions.Regex.IsMatch(name, @"uninstall|readme|release notes|documentation|website|\bmanual\b|\bhelp\b|\bfaq", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) continue;
            list.Add(new Dictionary<string, string> { { "name", name }, { "id", id } });
        }
        return list.OrderBy(a => a["name"], StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public static byte[] Icon(string id, int size) { return IconFrom("shell:AppsFolder\\" + id, size); }

    // source: an app in the Start menu's list, or the path of a program
    public static byte[] IconFrom(string source, int size) { return ImageOf(source, size, 4); } // 4 = icon only

    // What Explorer shows for a file: a small picture of what is in it, or its icon. Always square.
    public static byte[] PreviewOf(string file, int size) { return ImageOf(file, size, 0x20 | 0x100); }

    static byte[] ImageOf(string source, int size, int kind)
    {
        Native.IShellItemImageFactory f;
        var iid = typeof(Native.IShellItemImageFactory).GUID;
        if (Native.SHCreateItemFromParsingName(source, IntPtr.Zero, ref iid, out f) != 0) return null;
        IntPtr hbm;
        if (f.GetImage(new Native.SIZE { cx = size, cy = size }, kind, out hbm) != 0) return null;
        IntPtr dc = Native.GetDC(IntPtr.Zero);
        try
        {
            var bi = new Native.BITMAPINFO { size = 40, width = size, height = -size, planes = 1, bits = 32 };
            using (var bmp = new Bitmap(size, size, PixelFormat.Format32bppPArgb))
            {
                var d = bmp.LockBits(new Rectangle(0, 0, size, size), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                Native.GetDIBits(dc, hbm, 0, (uint)size, d.Scan0, ref bi, 0);
                bmp.UnlockBits(d);
                using (var m = new MemoryStream()) { bmp.Save(m, ImageFormat.Png); return m.ToArray(); }
            }
        }
        finally { Native.ReleaseDC(IntPtr.Zero, dc); Native.DeleteObject(hbm); }
    }
}
