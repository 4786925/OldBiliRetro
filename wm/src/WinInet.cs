using System;
using System.Runtime.InteropServices;
using System.Text;

namespace OldBiliRetro
{
    /// <summary>
    /// 直接调 WinInet。为什么不用 HttpWebRequest：
    ///   .NET CF 3.5 没有 ServerCertificateValidationCallback，而 WM6.5 的根证书库很老，
    ///   认不出 *.bilibili.com 的链 → TrustFailure。WinInet 有 SECURITY_FLAGS 可以先跑通，
    ///   之后再补自己的证书指纹校验。
    ///
    /// 所有步骤都过 Trace 记一行：CF 上后台线程一崩整个进程就退，
    /// 只有面包屑能告诉我们死在哪。
    /// </summary>
    public static class WinInet
    {
        const int INTERNET_OPTION_SECURITY_CERTIFICATE = 43;
        public static string LastCertSha1;

        public delegate void Tracer(string s);
        public static Tracer Trace;

        const int INTERNET_OPEN_TYPE_PRECONFIG = 0;
        const int INTERNET_SERVICE_HTTP = 3;
        const int INTERNET_OPTION_CONNECT_TIMEOUT = 2;
        const int INTERNET_OPTION_RECEIVE_TIMEOUT = 5;
        const int INTERNET_OPTION_SECURITY_FLAGS = 31;

        const int INTERNET_FLAG_RELOAD = unchecked((int)0x80000000);
        const int INTERNET_FLAG_NO_CACHE_WRITE = 0x04000000;
        const int INTERNET_FLAG_SECURE = 0x00800000;
        const int INTERNET_FLAG_NO_UI = 0x00000200;

        const int SECURITY_FLAG_IGNORE_REVOCATION = 0x00000080;
        const int SECURITY_FLAG_IGNORE_UNKNOWN_CA = 0x00000100;
        const int SECURITY_FLAG_IGNORE_CERT_CN_INVALID = 0x00001000;
        const int SECURITY_FLAG_IGNORE_CERT_DATE_INVALID = 0x00002000;
        const int SECURITY_FLAG_IGNORE_WRONG_USAGE = 0x00000200;

        const int HTTP_QUERY_STATUS_CODE = 19;

        [DllImport("wininet.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern IntPtr InternetOpen(string agent, int accessType, string proxy, string bypass, int flags);

        [DllImport("wininet.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern IntPtr InternetConnect(IntPtr hInternet, string server, int port,
            string user, string pass, int service, int flags, IntPtr ctx);

        [DllImport("wininet.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern IntPtr HttpOpenRequest(IntPtr hConnect, string verb, string path, string version,
            string referer, IntPtr acceptTypes, int flags, IntPtr ctx);

        [DllImport("wininet.dll", SetLastError = true)]
        static extern bool InternetSetOption(IntPtr hInternet, int option, ref int buffer, int len);

        [DllImport("wininet.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool HttpSendRequest(IntPtr hRequest, string headers, int headersLen,
            IntPtr optional, int optionalLen);

        [DllImport("wininet.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool HttpAddRequestHeaders(IntPtr hRequest, string headers, int headersLen, int modifiers);

        [DllImport("wininet.dll", SetLastError = true)]
        static extern bool InternetQueryOption(IntPtr hInternet, int dwOption, byte[] lpBuffer, ref int lpdwBufferLength);

        [DllImport("wininet.dll", SetLastError = true)]
        static extern bool InternetReadFile(IntPtr hFile, byte[] buffer, int count, out int read);

        [DllImport("wininet.dll", SetLastError = true)]
        static extern bool InternetCloseHandle(IntPtr h);

        [DllImport("wininet.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool HttpQueryInfo(IntPtr hRequest, int infoLevel,
            [Out] byte[] buf, ref int len, ref int index);

        static void Tr(string s) { if (Trace != null) Trace("  > " + s); }

        public static bool TryGet(string url, bool ignoreCert, int timeoutMs,
            out string body, out string err, out int status)
        {
            body = null;
            err = null;
            status = 0;
            IntPtr hOpen = IntPtr.Zero, hConn = IntPtr.Zero, hReq = IntPtr.Zero;
            try
            {
                Tr("wininet enter " + (ignoreCert ? "ignoreCA" : "strict"));
                Uri u = new Uri(url);
                bool secure = (u.Scheme == Uri.UriSchemeHttps);
                int port = secure ? 443 : 80;
                string path = u.PathAndQuery;
                if (path == null || path.Length == 0) path = "/";

                Tr("InternetOpen");
                hOpen = InternetOpen("OldBiliRetro/0.1", INTERNET_OPEN_TYPE_PRECONFIG, null, null, 0);
                if (hOpen == IntPtr.Zero) { err = "open " + LastErr(); return false; }

                int t = timeoutMs;
                InternetSetOption(hOpen, INTERNET_OPTION_CONNECT_TIMEOUT, ref t, 4);
                int t2 = timeoutMs;
                InternetSetOption(hOpen, INTERNET_OPTION_RECEIVE_TIMEOUT, ref t2, 4);

                Tr("InternetConnect " + u.Host + ":" + port);
                hConn = InternetConnect(hOpen, u.Host, port, null, null, INTERNET_SERVICE_HTTP, 0, IntPtr.Zero);
                if (hConn == IntPtr.Zero) { err = "connect " + LastErr(); return false; }

                int flags = INTERNET_FLAG_RELOAD | INTERNET_FLAG_NO_CACHE_WRITE | INTERNET_FLAG_NO_UI;
                if (secure) flags |= INTERNET_FLAG_SECURE;

                Tr("HttpOpenRequest " + path);
                hReq = HttpOpenRequest(hConn, "GET", path, "HTTP/1.1", null, IntPtr.Zero, flags, IntPtr.Zero);
                Tr("HttpOpenRequest -> " + (hReq == IntPtr.Zero ? "NULL " + LastErr() : "ok"));
                if (hReq == IntPtr.Zero) { err = "openrequest " + LastErr(); return false; }

                if (secure && ignoreCert)
                {
                    int sec = SECURITY_FLAG_IGNORE_REVOCATION
                            | SECURITY_FLAG_IGNORE_UNKNOWN_CA
                            | SECURITY_FLAG_IGNORE_CERT_CN_INVALID
                            | SECURITY_FLAG_IGNORE_CERT_DATE_INVALID
                            | SECURITY_FLAG_IGNORE_WRONG_USAGE;
                    InternetSetOption(hReq, INTERNET_OPTION_SECURITY_FLAGS, ref sec, 4);
                    Tr("security flags set");
                }

                // 先用 HttpAddRequestHeaders 加头（-1 = 零结尾），失败也不影响发送
                Tr("HttpAddRequestHeaders");
                bool addOk = false;
                try
                {
                    addOk = HttpAddRequestHeaders(hReq, "Referer: " + Net.Referer, -1, 0x20000000);
                    if (!addOk) Tr("addHeaders failed " + LastErr());
                }
                catch (Exception e) { Tr("addHeaders EX " + e.GetType().Name); }

                // 发送时不带任何头：绕过 HttpSendRequest 的字符串编组问题
                Tr("HttpSendRequest(null)");
                if (!HttpSendRequest(hReq, null, 0, IntPtr.Zero, 0))
                {
                    err = "send " + LastErr();
                    Tr("send failed " + err);
                    return false;
                }
                Tr("HttpSendRequest ok");
                LastCertSha1 = GrabCert(hReq);

                Tr("HttpQueryInfo");
                byte[] qbuf = new byte[64];
                int qlen = qbuf.Length, qidx = 0;
                if (HttpQueryInfo(hReq, HTTP_QUERY_STATUS_CODE, qbuf, ref qlen, ref qidx))
                {
                    // HttpQueryInfoW 返回的是宽字符，按 UTF-16 读
                    StringBuilder sb = new StringBuilder();
                    for (int i = 0; i + 1 < qbuf.Length; i += 2)
                    {
                        char ch = (char)(qbuf[i] | (qbuf[i + 1] << 8));
                        if (ch == 0) break;
                        sb.Append(ch);
                    }
                    status = ParseInt(sb.ToString());
                }
                Tr("status=" + status);

                Tr("InternetReadFile");
                StringBuilder bodySb = new StringBuilder();
                byte[] buf = new byte[4096];
                int read;
                while (InternetReadFile(hReq, buf, buf.Length, out read) && read > 0)
                    bodySb.Append(Encoding.UTF8.GetString(buf, 0, read));

                body = bodySb.ToString();
                Tr("read done len=" + body.Length);
                return true;
            }
            catch (Exception e)
            {
                err = e.GetType().Name;
                Tr("EX " + err);
                return false;
            }
            finally
            {
                try
                {
                    if (hReq != IntPtr.Zero) InternetCloseHandle(hReq);
                    if (hConn != IntPtr.Zero) InternetCloseHandle(hConn);
                    if (hOpen != IntPtr.Zero) InternetCloseHandle(hOpen);
                }
                catch { }
            }
        }

        /// <summary>从请求句柄里取服务器证书，算 SHA-1。拿不到就返回 null。</summary>
        static string GrabCert(IntPtr hReq)
        {
            try
            {
                byte[] buf = new byte[8192];
                int len = buf.Length;
                if (!InternetQueryOption(hReq, INTERNET_OPTION_SECURITY_CERTIFICATE, buf, ref len))
                {
                    Tr("cert query failed " + LastErr() + " need=" + len);
                    return null;
                }
                int n = 0;
                while (n < buf.Length && buf[n] != 0) n++;
                string s = Encoding.ASCII.GetString(buf, 0, n);
                Tr("cert raw len=" + s.Length + " head=" + (s.Length > 30 ? s.Substring(0, 30) : s));

                // 去掉 PEM 头尾和空白，再 base64 解码
                string b64 = s.Replace("-----BEGIN CERTIFICATE-----", "")
                              .Replace("-----END CERTIFICATE-----", "");
                StringBuilder sb = new StringBuilder();
                foreach (char c in b64)
                    if (!char.IsWhiteSpace(c)) sb.Append(c);
                byte[] der = Convert.FromBase64String(sb.ToString());
                byte[] hash = new System.Security.Cryptography.SHA1CryptoServiceProvider().ComputeHash(der);
                StringBuilder hex = new StringBuilder();
                foreach (byte b in hash) hex.Append(b.ToString("X2"));
                Tr("cert der=" + der.Length + " sha1=" + hex);
                return hex.ToString();
            }
            catch (Exception e)
            {
                Tr("cert EX " + e.GetType().Name);
                return null;
            }
        }

        // CF 3.5 没有 int.TryParse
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

        static string LastErr()
        {
            try { return "err=" + Marshal.GetLastWin32Error(); }
            catch { return "err=?"; }
        }
    }
}
