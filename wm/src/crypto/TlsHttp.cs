using System;
using System.Text;

namespace OldBiliRetro.Crypto
{
    /// <summary>
    /// 走自研 TLS 的极简 HTTP 客户端。
    /// 不用系统 Schannel、不用设备证书库：证书由 Chain.Validate 自己验到内置根。
    /// 一次性连接（Connection: close），先保证正确，之后再做连接复用。
    /// </summary>
    /// <summary>网络状态复位入口（休眠唤醒后调用）。</summary>
    public static class EndpointCache
    {
        public static void Drop()
        {
            try { TlsHttp.Drop(); } catch { }
            try { OldBiliRetro.Crypto.TlsClient.ResetNetworkState(); } catch { }
        }
    }

    public static class TlsHttp
    {
        public delegate void Logger(string s);
        public static Logger Log = delegate { };
        public static string LastPeerCert;

        /// <summary>GET 一个 https URL，返回响应体（不含响应头）；失败返回 null。</summary>
        public static bool SkipChainCheck;                 // 只给本地回环测试用
        public static string cookie;                       // buvid3/buvid4（以后还有 SESSDATA）
        public static string referer;                      // 覆盖默认 Referer（playurl 需要视频页）
        public static System.Collections.ArrayList LastSetCookies = new System.Collections.ArrayList();   // 登录要用

        public static string Get(string host, string path, out int status, out string err)
        {
            return Get(host, 443, path, out status, out err);
        }

        static Crypto.TlsClient conn;
        static string connHost;
        static int connPort;

        /// <summary>复用同一条 TLS 连接：省掉每次请求 1~2 秒的握手。</summary>
        public static string Get(string host, int port, string path, out int status, out string err)
        {
            status = 0;
            err = null;

            for (int attempt = 0; attempt < 2; attempt++)
            {
                if (conn == null || connHost != host || connPort != port || !conn.Alive)
                {
                    Drop();
                    Crypto.TlsClient c = new Crypto.TlsClient();
                    c.SkipChainCheck = SkipChainCheck;
                    c.Log = delegate (string s) { Log(s); };
                    string ce;
                    if (!c.Connect(host, port, out ce))
                    {
                        err = ce;
                        Drop();
                        if (attempt == 0) { System.Threading.Thread.Sleep(400); continue; }
                        return null;
                    }
                    conn = c; connHost = host; connPort = port;
                }

                string req = "GET " + path + " HTTP/1.1\r\n"
                           + "Host: " + host + "\r\n"
                           + "User-Agent: " + WebConst.UA + "\r\n"
                           + "Referer: " + (referer != null ? referer : WebConst.Referer) + "\r\n"
                           + "Accept: application/json, text/plain, */*\r\n"
                           + "Accept-Language: zh-CN,zh;q=0.9,en;q=0.8\r\n"
                           + "Origin: https://www.bilibili.com\r\n"
                           + "Accept-Encoding: identity\r\n"
                           + (string.IsNullOrEmpty(cookie) ? "" : ("Cookie: " + cookie + "\r\n"))
                           + "Connection: keep-alive\r\n\r\n";

                try { conn.SendApp(Encoding.ASCII.GetBytes(req)); }
                catch (Exception e) { err = e.GetType().Name; Drop(); continue; }

                int st; string e2;
                byte[] body = conn.ReadHttpResponse(out st, out e2);
                if (body == null)
                {
                    err = e2; Drop();
                    if (attempt == 0) continue;
                    return null;
                }

                status = st;
                // 把这次响应的 Set-Cookie 带出来（登录要靠它拿 SESSDATA）
                LastSetCookies = Crypto.TlsClient.LastSetCookies;
                Log("http " + status + " body=" + body.Length + " (复用连接) set-cookie="
                    + (LastSetCookies == null ? 0 : LastSetCookies.Count));
                return Encoding.UTF8.GetString(body, 0, body.Length);
            }
            return null;
        }

        /// <summary>POST 表单（点赞/回复等交互要用）。</summary>
        public static string Post(string host, string path, string form, out int status, out string err)
        {
            status = 0;
            err = null;
            if (conn == null || connHost != host || !conn.Alive)
            {
                Drop();
                Crypto.TlsClient c = new Crypto.TlsClient();
                c.SkipChainCheck = SkipChainCheck;
                c.Log = delegate (string s2) { Log(s2); };
                string ce;
                if (!c.Connect(host, 443, out ce)) { err = ce; return null; }
                conn = c; connHost = host; connPort = 443;
            }
            byte[] bodyBytes = Encoding.UTF8.GetBytes(form ?? "");
            string req = "POST " + path + " HTTP/1.1\r\n"
                       + "Host: " + host + "\r\n"
                       + "User-Agent: " + WebConst.UA + "\r\n"
                       + "Referer: " + (referer != null ? referer : WebConst.Referer) + "\r\n"
                       + "Accept: application/json, text/plain, */*\r\n"
                       + "Accept-Language: zh-CN,zh;q=0.9,en;q=0.8\r\n"
                       + "Origin: https://www.bilibili.com\r\n"
                       + "Content-Type: application/x-www-form-urlencoded\r\n"
                       + "Content-Length: " + bodyBytes.Length + "\r\n"
                       + (string.IsNullOrEmpty(cookie) ? "" : ("Cookie: " + cookie + "\r\n"))
                       + "Connection: keep-alive\r\n\r\n";
            try
            {
                conn.SendApp(Encoding.ASCII.GetBytes(req));
                conn.SendApp(bodyBytes);
            }
            catch (Exception e) { err = e.GetType().Name; Drop(); return null; }

            int st; string e2;
            byte[] body = conn.ReadHttpResponse(out st, out e2);
            if (body == null) { err = e2; Drop(); return null; }
            status = st;
            LastSetCookies = Crypto.TlsClient.LastSetCookies;
            Log("post " + status + " body=" + body.Length);
            return Encoding.UTF8.GetString(body, 0, body.Length);
        }

        public static void Drop()
        {
            if (conn != null) { try { conn.Close(); } catch { } }
            conn = null; connHost = null;
        }

        /// <summary>解 chunked 编码：每块是 "十六进制长度\r\n数据\r\n"，长度 0 结束。</summary>
        static byte[] Dechunk(byte[] buf, int pos)
        {
            System.Collections.Generic.List<byte> outp = new System.Collections.Generic.List<byte>();
            while (pos < buf.Length)
            {
                int lineEnd = pos;
                while (lineEnd + 1 < buf.Length && !(buf[lineEnd] == 13 && buf[lineEnd + 1] == 10)) lineEnd++;
                if (lineEnd + 1 >= buf.Length) break;

                int size = 0, digits = 0;
                for (int i = pos; i < lineEnd; i++)
                {
                    int d;
                    byte c = buf[i];
                    if (c >= '0' && c <= '9') d = c - '0';
                    else if (c >= 'a' && c <= 'f') d = c - 'a' + 10;
                    else if (c >= 'A' && c <= 'F') d = c - 'A' + 10;
                    else break;
                    size = size * 16 + d; digits++;
                }
                if (digits == 0) break;
                pos = lineEnd + 2;
                if (size == 0) break;
                if (pos + size > buf.Length) size = buf.Length - pos;
                for (int i = 0; i < size; i++) outp.Add(buf[pos + i]);
                pos += size + 2;   // 跳过块尾 CRLF
            }
            return outp.ToArray();
        }

        /// <summary>从响应头里取一个整数头（找不到返回 -1）。</summary>
        static int HeaderInt(string head, string name)
        {
            int i = head.IndexOf(name);
            if (i < 0) return -1;
            i += name.Length;
            while (i < head.Length && head[i] == ' ') i++;
            int v = 0, digits = 0;
            while (i < head.Length && head[i] >= '0' && head[i] <= '9')
            {
                v = v * 10 + (head[i] - '0'); i++; digits++;
            }
            return digits > 0 ? v : -1;
        }

        static int ParseInt(string s)
        {
            int v = 0;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c < '0' || c > '9') break;
                v = v * 10 + (c - '0');
            }
            return v;
        }
    }

    /// <summary>HTTP 层的固定头。</summary>
    public static class WebConst
    {
        public const string UA =
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) " +
            "Chrome/122.0.6261.95 Safari/537.36";
        public const string Referer = "https://www.bilibili.com";
    }
}
