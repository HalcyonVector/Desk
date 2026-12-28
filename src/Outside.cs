using System;
using System.IO;
using System.Net;
using System.Net.Sockets;

// Fetches public https pages for the widgets: no cookies, no private addresses, size and time limits.
static class Outside
{
    public class Result { public byte[] Body; public int Code; public string Type, Url; }
    const int MaxBytes = 5 * 1024 * 1024;

    static void Check(Uri u)
    {
        if (u.Scheme != "https" || !u.IsDefaultPort) throw new InvalidOperationException("only https is allowed");
        foreach (var ip in Dns.GetHostAddresses(u.DnsSafeHost)) if (IsPrivate(ip)) throw new InvalidOperationException("private address");
    }

    static bool IsPrivate(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        if (IPAddress.IsLoopback(ip)) return true;
        var b = ip.GetAddressBytes();
        if (ip.AddressFamily == AddressFamily.InterNetworkV6) return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || (b[0] & 0xfe) == 0xfc || ip.Equals(IPAddress.IPv6Any);
        return b[0] == 0 || b[0] == 10 || b[0] == 127 || (b[0] == 172 && b[1] >= 16 && b[1] < 32) || (b[0] == 192 && b[1] == 168)
            || (b[0] == 169 && b[1] == 254) || (b[0] == 100 && b[1] >= 64 && b[1] < 128) || b[0] >= 224;
    }

    public static Result Get(string url)
    {
        var u = new Uri(url);
        for (int hop = 0; hop < 6; hop++)
        {
            Check(u);
            var q = (HttpWebRequest)WebRequest.Create(u);
            q.AllowAutoRedirect = false;
            q.Timeout = q.ReadWriteTimeout = 8000;
            q.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64)";
            q.Accept = "*/*";
            q.AutomaticDecompression = DecompressionMethods.GZip;
            HttpWebResponse r;
            try { r = (HttpWebResponse)q.GetResponse(); }
            catch (WebException x) { r = x.Response as HttpWebResponse; if (r == null) throw; }
            using (r)
            {
                int code = (int)r.StatusCode;
                if (code >= 300 && code < 400 && r.Headers["Location"] != null) { u = new Uri(u, r.Headers["Location"]); continue; }
                using (var s = r.GetResponseStream())
                using (var m = new MemoryStream())
                {
                    var buf = new byte[32768];
                    int n;
                    while ((n = s.Read(buf, 0, buf.Length)) > 0)
                    {
                        m.Write(buf, 0, n);
                        if (m.Length > MaxBytes) throw new InvalidOperationException("response too large");
                    }
                    var type = (r.ContentType ?? "").Replace("\r", "").Replace("\n", "");
                    return new Result { Body = m.ToArray(), Code = code, Type = type.Length > 0 ? type : "application/octet-stream", Url = u.AbsoluteUri };
                }
            }
        }
        throw new InvalidOperationException("too many redirects");
    }
}
