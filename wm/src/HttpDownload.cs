using System;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace OldBiliRetro
{
    /// <summary>
    /// 纯 HTTP 下载（CDN 的 http 直链）。支持跟随 301/302/303/307 重定向 ——
    /// B 站 CDN 经常先回一个 302 再给真实文件，不跟就会把跳转页存成 .mp4。
    /// </summary>
    public static class HttpDownload
    {
        public delegate void Progress(long got, long total);
        public delegate void Logger(string s);
        public static Logger OnLog;
        public static void Log(string s) { if (OnLog != null) OnLog(s); }

        public static long Preallocate;
        public static volatile bool Cancel;

        public static bool GetToFile(string host, int port, string pathq, string referer,
                                     string file, Progress cb, out long total, out string err)
        {
            total = 0;
            err = null;

            for (int hop = 0; hop < 5; hop++)
            {
                Socket s = null;
                try
                {
                    IPAddress ip = Resolve(host);
                    if (ip == null) { err = "dns fail"; return false; }

                    s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                    IAsyncResult ar = s.BeginConnect(new IPEndPoint(ip, port), null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(9000, false)) { err = "connect timeout"; s.Close(); return false; }
                    s.EndConnect(ar);

                    string req = "GET " + pathq + " HTTP/1.1\r\n"
                               + "Host: " + host + "\r\n"
                               + "User-Agent: " + Crypto.WebConst.UA + "\r\n"
                               + "Referer: " + referer + "\r\n"
                               + "Accept: */*\r\n"
                               + "Connection: close\r\n\r\n";
                    s.Send(Encoding.ASCII.GetBytes(req));

                    // ---- 读响应头
                    byte[] hbuf = new byte[8192];
                    int hn = 0, hhe = -1;
                    while (hhe < 0 && hn < hbuf.Length - 8)
                    {
                        int r = s.Receive(hbuf, hn, hbuf.Length - hn, SocketFlags.None);
                        if (r <= 0) break;
                        hn += r;
                        for (int i = 0; i + 3 < hn; i++)
                            if (hbuf[i] == 13 && hbuf[i + 1] == 10 && hbuf[i + 2] == 13 && hbuf[i + 3] == 10)
                            { hhe = i; break; }
                    }
                    if (hhe < 0) { err = "no header"; s.Close(); return false; }

                    string head = Encoding.ASCII.GetString(hbuf, 0, hhe);
                    int status = 0;
                    int sp = head.IndexOf(' ');
                    if (sp > 0 && sp + 4 <= head.Length) status = ParseInt3(head.Substring(sp + 1, 3));
                    Log("http " + status + " hop" + hop);

                    // ---- 重定向
                    if (status == 301 || status == 302 || status == 303 || status == 307)
                    {
                        string loc = HeadVal(head, "location");
                        if (loc == null) { err = "302 但没有 Location"; s.Close(); return false; }
                        Log("重定向 -> " + loc.Substring(0, Math.Min(70, loc.Length)));
                        s.Close();

                        string nh, np;
                        int nport;
                        bool ssl;
                        if (!URL.Split(loc, out nh, out nport, out np, out ssl)) { err = "Location 解析失败"; return false; }
                        host = nh; port = ssl ? 80 : nport; pathq = np;   // 只用明文，https 目标也走 80
                        continue;
                    }

                    if (status != 200 && status != 206) { err = "HTTP " + status; s.Close(); return false; }

                    bool chunked = head.ToLower().IndexOf("transfer-encoding: chunked") >= 0;
                    long contentLength = -1;
                    string cl = HeadVal(head, "content-length");
                    if (cl != null) contentLength = ParseLong(cl);
                    total = contentLength;

                    // ---- 写文件（预分配 + 允许播放器同时读）
                    using (System.IO.FileStream fs = new System.IO.FileStream(
                               file, System.IO.FileMode.Create, System.IO.FileAccess.Write, System.IO.FileShare.Read))
                    {
                        if (Preallocate > 0 && Preallocate > contentLength)
                        {
                            try { fs.SetLength(Preallocate); } catch { }
                        }

                        byte[] buf = new byte[16384];
                        long written = 0;

                        int carry = hn - hhe - 4;
                        if (carry > 0)
                        {
                            fs.Write(hbuf, hhe + 4, carry);
                            written += carry;
                        }

                        while (true)
                        {
                            if (Cancel) { err = "已取消"; s.Close(); return false; }
                            int r = s.Receive(buf, 0, buf.Length, SocketFlags.None);
                            if (r <= 0) break;
                            if (!chunked)
                            {
                                fs.Write(buf, 0, r);
                                written += r;
                            }
                            else
                            {
                                int pos = 0;
                                while (pos < r)
                                {
                                    int le = pos;
                                    while (le + 1 < r && !(buf[le] == 13 && buf[le + 1] == 10)) le++;
                                    if (le + 1 >= r) break;
                                    int sz = 0, dg = 0;
                                    for (int i = pos; i < le; i++)
                                    {
                                        byte c = buf[i]; int dv;
                                        if (c >= '0' && c <= '9') dv = c - '0';
                                        else if (c >= 'a' && c <= 'f') dv = c - 'a' + 10;
                                        else if (c >= 'A' && c <= 'F') dv = c - 'A' + 10;
                                        else break;
                                        sz = sz * 16 + dv; dg++;
                                    }
                                    if (dg == 0) break;
                                    pos = le + 2;
                                    if (sz == 0) { pos = r; break; }
                                    if (pos + sz > r) sz = r - pos;
                                    fs.Write(buf, pos, sz);
                                    written += sz;
                                    pos += sz + 2;
                                }
                            }
                            if (cb != null) cb(written, contentLength > 0 ? contentLength : Preallocate);
                            if (!chunked && contentLength > 0 && written >= contentLength) break;
                        }

                        fs.Flush();
                        total = written;
                        if (written == 0) { err = "0 字节"; s.Close(); return false; }
                        s.Close();
                        return true;
                    }
                }
                catch (Exception e)
                {
                    err = e.GetType().Name + " " + e.Message;
                    if (s != null) { try { s.Close(); } catch { } }
                    return false;
                }
            }

            err = "重定向次数过多";
            return false;
        }

        static IPAddress Resolve(string host)
        {
            try { return IPAddress.Parse(host); }
            catch { }
            try
            {
                IPAddress[] a = Dns.GetHostEntry(host).AddressList;
                for (int i = 0; i < a.Length; i++)
                    if (a[i].AddressFamily == AddressFamily.InterNetwork) return a[i];
            }
            catch { }
            return null;
        }

        static string HeadVal(string head, string name)
        {
            string[] lines = head.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string l = lines[i].Trim();
                int colon = l.IndexOf(':');
                if (colon <= 0) continue;
                if (l.Substring(0, colon).Trim().ToLower() == name) return l.Substring(colon + 1).Trim();
            }
            return null;
        }

        static int ParseInt3(string s)
        {
            int v = 0;
            for (int i = 0; i < s.Length; i++) { if (s[i] < '0' || s[i] > '9') break; v = v * 10 + (s[i] - '0'); }
            return v;
        }

        static long ParseLong(string s)
        {
            long v = 0;
            for (int i = 0; i < s.Length; i++) { if (s[i] < '0' || s[i] > '9') break; v = v * 10 + (s[i] - '0'); }
            return v;
        }
    }

    /// <summary>URL 拆解，下载和代理共用。</summary>
    public static class URL
    {
        public static bool Split(string url, out string host, out int port, out string pathq, out bool https)
        {
            host = null; port = 80; pathq = "/"; https = false;
            try
            {
                string rest = url;
                int scheme = rest.IndexOf("://");
                if (scheme >= 0)
                {
                    https = rest.Substring(0, scheme).ToLower() == "https";
                    rest = rest.Substring(scheme + 3);
                }
                int slash = rest.IndexOf('/');
                string hostport = slash >= 0 ? rest.Substring(0, slash) : rest;
                pathq = slash >= 0 ? rest.Substring(slash) : "/";
                int colon = hostport.LastIndexOf(':');
                if (colon > 0) { host = hostport.Substring(0, colon); port = int.Parse(hostport.Substring(colon + 1)); }
                else { host = hostport; port = https ? 443 : 80; }
                return host.Length > 0;
            }
            catch { return false; }
        }
    }
}
