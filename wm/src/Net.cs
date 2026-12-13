using System;
using System.IO;
using System.Net;
using System.Text;

namespace OldBiliRetro
{
    /// <summary>
    /// 最小 HTTP 客户端。走系统栈（WinInet + Schannel），TLS 版本由 ROM 决定（WM6.5 = TLS 1.0）。
    ///
    /// 坑记录：
    ///   1. Referer 是受限头，必须用 req.Referer 属性，Headers.Add 会抛 ArgumentException；
    ///   2. CF 上异常的 Message 依赖 NETCFv35.Messages.*.cab，没装就只剩一句废话，
    ///      所以日志里只记类型名 / WebException.Status / 出错阶段。
    /// </summary>
    public static class Net
    {
        public const string UA =
            "Mozilla/5.0 (Linux; U; Android 4.0.4; zh-cn; GT-I9100 Build/IMM76D) AppleWebKit/534.30 " +
            "(KHTML, like Gecko) Version/4.0 Mobile Safari/534.30";

        public const string Referer = "https://www.bilibili.com";

        public static bool TryGet(string url, int timeoutMs, out string body, out string err)
        {
            body = null;
            err = null;
            string stage = "create";
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);

                stage = "props";
                req.Method = "GET";
                req.UserAgent = UA;
                try { req.Referer = Referer; } catch { }
                req.Timeout = timeoutMs;
                try { req.ReadWriteTimeout = timeoutMs; } catch { }
                try { req.KeepAlive = false; } catch { }

                stage = "send";
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    stage = "read";
                    using (Stream s = resp.GetResponseStream())
                    using (StreamReader sr = new StreamReader(s))
                        body = sr.ReadToEnd();
                    stage = "ok:" + (int)resp.StatusCode;
                }
                return true;
            }
            catch (WebException we)
            {
                err = "WebException[" + we.Status + "] at " + stage;
                try
                {
                    if (we.Response != null)
                        err += " http=" + (int)((HttpWebResponse)we.Response).StatusCode;
                }
                catch { }
                return false;
            }
            catch (Exception e)
            {
                err = e.GetType().Name + " at " + stage;
                return false;
            }
        }

        public static string Head(string s, int n)
        {
            if (s == null) return "";
            s = s.Replace("\r", " ").Replace("\n", " ");
            return s.Length <= n ? s : s.Substring(0, n);
        }
    }
}
