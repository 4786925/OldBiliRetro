using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace OldBiliRetro
{
    /// <summary>
    /// 本地 HTTP 代理：让系统播放器"在线播放"。
    /// 播放器只会说普通 HTTP，代理负责连 CDN（跟随重定向）、透传 Range、边收边转。
    /// </summary>
    public static class StreamProxy
    {
        public static int Port = 8899;

        /// <summary>设备的局域网 IP（有些播放器拒绝 127.0.0.1，要用真实网卡地址）。</summary>
        public static string LanIp()
        {
            try
            {
                IPHostEntry he = Dns.GetHostEntry(Dns.GetHostName());
                for (int i = 0; i < he.AddressList.Length; i++)
                    if (he.AddressList[i].AddressFamily == AddressFamily.InterNetwork)
                        return he.AddressList[i].ToString();
            }
            catch { }
            return "127.0.0.1";
        }
        public static bool IgnoreRange = false;
        public static string LastError;

        static Socket listener;
        static Thread acceptThread;
        static string upHost, upPath, referer;
        static int upPort;
        static volatile bool stopping;

        public static bool Running { get { return listener != null; } }

        public delegate void Logger(string s);
        public static Logger Log = delegate { };

        public static bool Start(string url, string refererUrl, out string err)
        {
            err = null;
            Stop();

            string host, pathq;
            int port;
            bool https;
            if (!URL.Split(url, out host, out port, out pathq, out https)) { err = "URL 解析失败"; return false; }
            if (https) port = 80;              // 上行只走明文

            upHost = host; upPort = port; upPath = pathq; referer = refererUrl;
            stopping = false;

            try
            {
                listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                listener.Bind(new IPEndPoint(IPAddress.Any, Port));   // 回环 + 局域网都监听
                listener.Listen(4);
            }
            catch (Exception e)
            {
                LastError = e.Message;
                err = "端口 " + Port + " 监听失败：" + e.Message;
                listener = null;
                return false;
            }

            acceptThread = new Thread(AcceptLoop);
            acceptThread.IsBackground = true;
            acceptThread.Start();
            Log("代理已启动 127.0.0.1:" + Port + " -> " + upHost + ":" + upPort);
            return true;
        }

        public static void Stop()
        {
            stopping = true;
            try { if (listener != null) listener.Close(); } catch { }
            listener = null;
        }

        static void AcceptLoop()
        {
            while (!stopping)
            {
                Socket c = null;
                try { c = listener.Accept(); }
                catch { break; }
                Socket cc = c;
                Thread t = new Thread(delegate () { Serve(cc); });
                t.IsBackground = true;
                t.Start();
            }
        }

        static void Serve(Socket client)
        {
            // 一条连接上可以来多个请求（播放器要靠 Range 在同一个连接里 seek）
            for (int round = 0; round < 64; round++)
            {
                if (!ServeOne(client)) break;
                // 等下一个请求，10 秒没有就关
                try
                {
                    if (!client.Poll(10000000, SelectMode.SelectRead)) break;
                }
                catch { break; }
            }
            try { client.Close(); } catch { }
        }

        /// <summary>处理一个请求。返回 true 表示这条连接还能继续用。</summary>
        static bool ServeOne(Socket client)
        {
            string stage = "start";
            Socket up = null;
            bool keepAlive = false;
            try
            {
                // 1) 读播放器请求 —— 必须读满 \r\n\r\n，
                //    播放器的请求常常分几个 TCP 段到达，抢答会让它直接断开。
                byte[] buf = new byte[8192];
                int n = 0;
                while (n < buf.Length - 1)
                {
                    int r = client.Receive(buf, n, buf.Length - n, SocketFlags.None);
                    if (r <= 0) return false;
                    n += r;
                    bool done = false;
                    for (int i = 0; i + 3 < n; i++)
                        if (buf[i] == 13 && buf[i + 1] == 10 && buf[i + 2] == 13 && buf[i + 3] == 10)
                        { done = true; break; }
                    if (done) break;
                }
                if (n <= 0) return false;
                string req = Encoding.ASCII.GetString(buf, 0, n);

                // 客户端是否要求保持连接
                string conn = "";
                {
                    string[] ls = req.Split('\n');
                    for (int i = 0; i < ls.Length; i++)
                    {
                        string l = ls[i].Trim();
                        if (l.ToLower().StartsWith("connection:")) conn = l.Substring(11).Trim().ToLower();
                    }
                }
                keepAlive = conn.IndexOf("keep-alive") >= 0;

                bool isHead = req.StartsWith("HEAD");
                string range = null;
                string[] lines = req.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    string l = lines[i].Trim();
                    int colon = l.IndexOf(':');
                    if (colon <= 0) continue;
                    if (l.Substring(0, colon).Trim().ToLower() == "range") range = l.Substring(colon + 1).Trim();
                }
                stage = "读完请求";
                {
                    int nl = req.IndexOf("\r\n");
                    string line1 = nl > 0 ? req.Substring(0, nl) : req;
                    Log("代理请求 " + line1 + "  [" + (range == null ? "无Range" : range) + "]");
                }

                // 2) 连上游（跟随重定向）
                byte[] hbuf = new byte[8192];
                int hn = 0, hhe = -1, status = 0;
                string uh = upHost, upath = upPath;
                int uport = upPort;

                for (int hop = 0; hop < 5; hop++)
                {
                    IPAddress ip = null;
                    try { ip = IPAddress.Parse(uh); }
                    catch
                    {
                        IPAddress[] a = Dns.GetHostEntry(uh).AddressList;
                        for (int i = 0; i < a.Length; i++)
                            if (a[i].AddressFamily == AddressFamily.InterNetwork) { ip = a[i]; break; }
                    }
                    if (ip == null) { Log("上游 DNS 失败"); return false; }

                    up = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                    IAsyncResult ar = up.BeginConnect(new IPEndPoint(ip, uport), null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(8000, false))
                    { Log("上游连接超时"); up.Close(); return false; }
                    try { up.EndConnect(ar); }
                    catch (Exception ce) { Log("上游连接失败 " + ce.GetType().Name); up.Close(); return false; }
                    stage = "上游已连";

                    StringBuilder sb = new StringBuilder();
                    sb.Append(isHead ? "HEAD " : "GET ").Append(upath).Append(" HTTP/1.1\r\n");
                    sb.Append("Host: ").Append(uh).Append("\r\n");
                    // 透传 Range：播放器要 206 才会按"可跳转的资源"处理，
                    // 一律回 200 全量会让 WMP 走到最后报 0x8000FFFF。
                    if (!IgnoreRange && range != null) sb.Append("Range: ").Append(range).Append("\r\n");
                    else if (IgnoreRange && range != null) Log("忽略客户端 Range " + range);
                    sb.Append("Referer: ").Append(referer).Append("\r\n");
                    sb.Append("User-Agent: ").Append(Crypto.WebConst.UA).Append("\r\n");
                    sb.Append("Accept: */*\r\n");
                    sb.Append("Connection: close\r\n\r\n");
                    up.Send(Encoding.ASCII.GetBytes(sb.ToString()));
                    stage = "已发请求";

                    hn = 0; hhe = -1;
                    while (hhe < 0 && hn < hbuf.Length - 8)
                    {
                        int r = up.Receive(hbuf, hn, hbuf.Length - hn, SocketFlags.None);
                        if (r <= 0) break;
                        hn += r;
                        for (int i = 0; i + 3 < hn; i++)
                            if (hbuf[i] == 13 && hbuf[i + 1] == 10 && hbuf[i + 2] == 13 && hbuf[i + 3] == 10)
                            { hhe = i; break; }
                    }
                    if (hhe < 0) { Log("上游无响应"); up.Close(); return false; }
                    stage = "读到上游头";

                    string hd = Encoding.ASCII.GetString(hbuf, 0, hhe);
                    int sp = hd.IndexOf(' ');
                    status = 0;
                    if (sp > 0 && sp + 4 <= hd.Length) status = ParseInt3(hd.Substring(sp + 1, 3));
                    Log("上游 hop" + hop + " " + status);

                    if (status == 301 || status == 302 || status == 303 || status == 307)
                    {
                        string loc = HeadVal(hd, "location");
                        up.Close(); up = null;
                        if (loc == null) { Log("重定向无 Location"); return false; }
                        string nh, np;
                        int np2;
                        bool ssl;
                        if (!URL.Split(loc, out nh, out np2, out np, out ssl)) { Log("Location 解析失败"); return false; }
                        uh = nh; uport = ssl ? 80 : np2; upath = np;
                        Log("跟随重定向 -> " + uh + ":" + uport);
                        continue;
                    }
                    break;
                }

                // 3) 回播放器一个干净的响应
                string head = Encoding.ASCII.GetString(hbuf, 0, hhe);
                bool chunked = head.ToLower().IndexOf("transfer-encoding: chunked") >= 0;
                string clen = HeadVal(head, "content-length");
                string crange = HeadVal(head, "content-range");
                string ctype = HeadVal(head, "content-type");
                Log("上游 type=" + (ctype ?? "?") + " len=" + (clen ?? "?") + " range=" + (crange ?? "-")
                    + " chunked=" + chunked);

                if (clen == null && crange != null)
                {
                    int dash = crange.IndexOf('-');
                    int slash = crange.IndexOf('/');
                    if (dash > 6 && slash > dash)
                    {
                        long a = ParseLong(crange.Substring(6, dash - 6));
                        long b = ParseLong(crange.Substring(dash + 1, slash - dash - 1));
                        if (b >= a) clen = (b - a + 1).ToString();
                    }
                }

                // 没有 Content-Length 就不能 keep-alive（客户端找不到响应边界）
                if (clen == null) keepAlive = false;

                // 客户端要的是"整个文件"（bytes=0-）时，回 200 而不是 206：
                // 很多播放器收到 206 会按"分片"处理，读完却拿不到完整实体，报 E_UNEXPECTED。
                bool fullRange = false;
                if (status == 206 && crange != null && clen != null)
                {
                    try
                    {
                        string cr = crange.Trim();
                        if (cr.StartsWith("bytes "))
                        {
                            string spec = cr.Substring(6);
                            int slash = spec.IndexOf('/');
                            string rng = slash > 0 ? spec.Substring(0, slash) : spec;
                            int dash = rng.IndexOf('-');
                            long a = ParseLong(rng.Substring(0, dash));
                            long b = ParseLong(rng.Substring(dash + 1));
                            long tot = slash > 0 ? ParseLong(spec.Substring(slash + 1)) : -1;
                            fullRange = (a == 0 && tot > 0 && b == tot - 1);
                        }
                    }
                    catch { }
                }
                if (fullRange) { status = 200; crange = null; }

                StringBuilder outh = new StringBuilder();
                outh.Append("HTTP/1.1 ").Append(status).Append(' ')
                    .Append(status == 206 ? "Partial Content" : "OK").Append("\r\n");
                outh.Append("Content-Type: ").Append(ctype != null ? ctype : "video/mp4").Append("\r\n");
                if (clen != null) outh.Append("Content-Length: ").Append(clen).Append("\r\n");
                if (crange != null) outh.Append("Content-Range: ").Append(crange).Append("\r\n");
                outh.Append("Accept-Ranges: bytes\r\n");
                outh.Append(keepAlive ? "Connection: keep-alive\r\n\r\n" : "Connection: close\r\n\r\n");
                byte[] ob = Encoding.ASCII.GetBytes(outh.ToString());
                stage = "回响应头";
                SendAll(client, ob, 0, ob.Length);

                if (isHead) { up.Close(); return keepAlive; }

                // 4) 转发正文
                stage = "转发正文";
                int carry = hn - hhe - 4;
                stage = "发首包";
                if (carry > 0) SendAll(client, hbuf, hhe + 4, carry);
                Log("首包 " + carry + " 字节已发");

                byte[] body = new byte[16384];
                while (true)
                {
                    stage = "收上游正文";
                    int r = up.Receive(body, 0, body.Length, SocketFlags.None);
                    if (r <= 0) { Log("上游正文结束 r=" + r); break; }
                    stage = "发播放器 " + r + "B";
                    if (!chunked) { SendAll(client, body, 0, r); stage = "转发正文"; continue; }

                    int pos = 0;
                    while (pos < r)
                    {
                        int le = pos;
                        while (le + 1 < r && !(body[le] == 13 && body[le + 1] == 10)) le++;
                        if (le + 1 >= r) break;
                        int sz = 0, dg = 0;
                        for (int i = pos; i < le; i++)
                        {
                            byte c = body[i]; int dv;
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
                        SendAll(client, body, pos, sz);
                        pos += sz + 2;
                    }
                }

                if (up != null) up.Close();
                return keepAlive;
            }
            catch (Exception e)
            {
                Log("代理异常@" + stage + " " + e.GetType().Name);
                try { if (up != null) up.Close(); } catch { }
                return false;
            }
        }

        /// <summary>
        /// 用一次 Range: bytes=0-0 探测线路，并**跟随重定向**，返回最终可用地址。
        /// CDN 经常先回 302，不跟随就会把好线路全判成失败。
        /// </summary>
        public static bool Probe(string url, out string finalUrl, out string why)
        {
            finalUrl = null;
            why = null;
            string cur = url;

            for (int hop = 0; hop < 5; hop++)
            {
                string host, pathq;
                int port;
                bool https;
                if (!URL.Split(cur, out host, out port, out pathq, out https)) { why = "URL 解析失败"; return false; }

                Socket s = null;
                try
                {
                    IPAddress ip = null;
                    try { ip = IPAddress.Parse(host); }
                    catch
                    {
                        IPAddress[] a = Dns.GetHostEntry(host).AddressList;
                        for (int i = 0; i < a.Length; i++)
                            if (a[i].AddressFamily == AddressFamily.InterNetwork) { ip = a[i]; break; }
                    }
                    if (ip == null) { why = "DNS 失败"; return false; }

                    s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                    IAsyncResult ar = s.BeginConnect(new IPEndPoint(ip, 80), null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(6000, false)) { why = "连接超时"; return false; }
                    s.EndConnect(ar);

                    string req = "GET " + pathq + " HTTP/1.1\r\nHost: " + host + "\r\n"
                               + "Range: bytes=0-0\r\nReferer: https://www.bilibili.com/\r\n"
                               + "User-Agent: " + Crypto.WebConst.UA + "\r\nConnection: close\r\n\r\n";
                    s.Send(Encoding.ASCII.GetBytes(req));

                    byte[] buf = new byte[1024];
                    int n = s.Receive(buf);
                    if (n <= 0) { why = "无响应"; return false; }
                    string head = Encoding.ASCII.GetString(buf, 0, n);
                    int sp = head.IndexOf(' ');
                    int status = 0;
                    if (sp > 0 && sp + 4 <= head.Length) status = ParseInt3(head.Substring(sp + 1, 3));

                    if (status == 301 || status == 302 || status == 303 || status == 307)
                    {
                        string loc = HeadVal(head, "location");
                        if (loc == null) { why = "302 无 Location"; return false; }
                        if (loc.StartsWith("http://") || loc.StartsWith("https://")) cur = loc;
                        else if (loc.StartsWith("/")) cur = "http://" + host + loc;
                        else cur = "http://" + host + "/" + loc;
                        continue;
                    }

                    if (status == 200 || status == 206) { finalUrl = cur; return true; }
                    why = "HTTP " + status;
                    return false;
                }
                catch (Exception e) { why = e.GetType().Name; return false; }
                finally { if (s != null) { try { s.Close(); } catch { } } }
            }
            why = "重定向过多";
            return false;
        }

        static void SendAll(Socket s, byte[] buf, int off, int len)
        {
            if (len <= 0) return;
            byte[] t;
            if (off == 0 && len == buf.Length) t = buf;
            else { t = new byte[len]; Array.Copy(buf, off, t, 0, len); }

            int p = 0;
            while (p < len)
            {
                byte[] chunk;
                if (p == 0) chunk = t;
                else { chunk = new byte[len - p]; Array.Copy(t, p, chunk, 0, chunk.Length); }
                int n = s.Send(chunk, chunk.Length, SocketFlags.None);
                if (n <= 0) break;
                p += n;
            }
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
}
