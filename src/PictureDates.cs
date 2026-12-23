// When each picture was taken, for "On this day" in the Photos widget. The date comes from the file's
// name or from what the camera saved inside it, never from when the file was copied or changed.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

static class PictureDates
{
    static readonly string file = Path.Combine(Program.Data, "picture-dates.txt"); // so each picture is only opened once
    static readonly object turn = new object();
    static readonly Regex named = new Regex(@"(?<!\d)((?:19|20)\d\d)([-_.]?)(0[1-9]|1[0-2])\2(0[1-9]|[12]\d|3[01])(?!\d)");

    class Known { public long Changed; public string Day; }

    // Pictures in a folder taken on this day in earlier years, with the year of each.
    public static Dictionary<string, string> On(string folder, int month, int day)
    {
        var all = Pictures.List(folder);
        var want = month.ToString("00") + day.ToString("00");
        var now = DateTime.Now.Year.ToString();
        var found = new Dictionary<string, string>();
        lock (turn)
        {
            var known = Load();
            bool changed = false;
            foreach (var path in all)
            {
                Known k;
                long at;
                try { at = File.GetLastWriteTimeUtc(path).Ticks; } catch (IOException) { continue; } catch (UnauthorizedAccessException) { continue; }
                if (!known.TryGetValue(path, out k) || k.Changed != at)
                {
                    known[path] = k = new Known { Changed = at, Day = Taken(path) };
                    changed = true;
                }
                if (k.Day.Length == 8 && k.Day.EndsWith(want) && !k.Day.StartsWith(now)) found[path] = k.Day.Substring(0, 4);
            }
            if (changed)
            {
                var here = new HashSet<string>(all, StringComparer.OrdinalIgnoreCase);
                var under = folder.TrimEnd('\\') + "\\";
                File.WriteAllLines(file, known.Where(x => here.Contains(x.Key) || !x.Key.StartsWith(under, StringComparison.OrdinalIgnoreCase))
                    .Select(x => x.Value.Changed + "\t" + x.Value.Day + "\t" + x.Key));
            }
        }
        return found;
    }

    static Dictionary<string, Known> Load()
    {
        var all = new Dictionary<string, Known>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(file)) return all;
        foreach (var line in File.ReadLines(file))
        {
            var p = line.Split(new[] { '\t' }, 3);
            long at;
            if (p.Length == 3 && long.TryParse(p[0], out at)) all[p[2]] = new Known { Changed = at, Day = p[1] };
        }
        return all;
    }

    // yyyyMMdd, or empty when the picture does not say.
    static string Taken(string path)
    {
        try { var inside = Camera(path); if (inside != "") return inside; }
        catch (IOException) { } catch (UnauthorizedAccessException) { } catch (IndexOutOfRangeException) { } catch (ArgumentException) { }
        var m = named.Match(Path.GetFileNameWithoutExtension(path));
        return m.Success ? Real(m.Groups[1].Value + m.Groups[3].Value + m.Groups[4].Value) : "";
    }

    static string Real(string day)
    {
        DateTime d;
        return DateTime.TryParseExact(day, "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out d) && d.Year >= 1980 && d <= DateTime.Now ? day : "";
    }

    // The camera's own "date taken", near the start of a JPEG file.
    static string Camera(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext != ".jpg" && ext != ".jpeg") return "";
        var b = new byte[65536];
        int got = 0;
        using (var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096))
            for (int n; got < b.Length && (n = s.Read(b, got, b.Length - got)) > 0;) got += n;
        if (got < 4 || b[0] != 0xFF || b[1] != 0xD8) return "";
        for (int p = 2; p + 10 < got && b[p] == 0xFF && b[p + 1] != 0xDA; p += 2 + (b[p + 2] << 8 | b[p + 3]))
        {
            if (b[p + 1] != 0xE1 || Encoding.ASCII.GetString(b, p + 4, 4) != "Exif") continue;
            int t = p + 10;
            bool little = b[t] == 'I';
            int more = Find(b, t, t + Num(b, t + 4, 4, little), 0x8769, little);
            if (more == 0) return "";
            int taken = Find(b, t, t + Num(b, more + 8, 4, little), 0x9003, little);
            if (taken == 0) return "";
            var text = Encoding.ASCII.GetString(b, t + Num(b, taken + 8, 4, little), 10); // 2021:12:23
            return Real(text.Replace(":", "").Replace("-", ""));
        }
        return "";
    }

    static int Num(byte[] b, int at, int size, bool little)
    {
        int v = 0;
        for (int i = 0; i < size; i++) v = v << 8 | b[little ? at + size - 1 - i : at + i];
        return v;
    }

    static int Find(byte[] b, int t, int list, int tag, bool little)
    {
        int n = Num(b, list, 2, little);
        for (int i = 0; i < n; i++) if (Num(b, list + 2 + i * 12, 2, little) == tag) return list + 2 + i * 12;
        return 0;
    }
}
