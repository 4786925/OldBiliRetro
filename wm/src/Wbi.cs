using System;
using System.Collections;
using System.Text;
using OldBiliRetro.Crypto;

namespace OldBiliRetro
{
    /// <summary>
    /// B 站 WBI 签名。2023 年后很多接口（含 playurl）没有 w_rid 就返回 -412。
    /// 算法：从 nav 接口的 wbi_img 取两个 32 字符 key，拼起来按固定表重排得到 mixin_key，
    /// 再把参数排序拼接后 md5(query + mixin_key)。
    /// </summary>
    public static class Wbi
    {
        // 官方前端里的重排表
        static readonly int[] Table = {
            46,47,18,2,53,8,23,32,15,50,10,31,58,3,45,35,27,43,5,49,33,9,42,19,29,28,14,39,
            12,38,41,13,37,48,7,16,24,55,40,61,26,17,0,1,60,51,30,4,22,25,54,21,56,59,6,63,
            57,62,11,36,20,34,44,52
        };

        static string mixinKey;
        static long keyTime;

        public static string LastError;

        // ---- 测试钩子：固定 wts / 直接给 mixin_key，便于对拍
        public static long WtsOverride;
        public static void UseTestKey(string k) { mixinKey = k; keyTime = Now(); }

        /// <summary>取 mixin_key（缓存 10 分钟）。</summary>
        public static bool EnsureKeys()
        {
            if (mixinKey != null && Now() - keyTime < 600)
                return true;

            int st;
            string err;
            TlsHttp.cookie = Bili.Cookie();          // 指纹 Cookie，缺了 nav 也可能被拦
            string body = TlsHttp.Get("api.bilibili.com", "/x/web-interface/nav", out st, out err);
            if (body == null) { LastError = "nav: " + err; return false; }

            object root = Json.Parse(body);
            string img = Json.S(root, "data.wbi_img.img_url");
            string sub = Json.S(root, "data.wbi_img.sub_url");
            if (img == null || sub == null) { LastError = "nav 没有 wbi_img"; return false; }

            string raw = BaseName(img) + BaseName(sub);
            if (raw.Length < 64) { LastError = "key 长度不对 " + raw.Length; return false; }

            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < Table.Length; i++) sb.Append(raw[Table[i]]);
            mixinKey = sb.ToString().Substring(0, 32);
            keyTime = Now();
            LastError = null;
            return true;
        }

        /// <summary>Unix 秒。注意 DateTime.Ticks 是从公元 1 年算起的，要减掉纪元偏移。</summary>
        static long Now()
        {
            return (DateTime.UtcNow.Ticks - 621355968000000000L) / TimeSpan.TicksPerSecond;
        }

        static string BaseName(string url)
        {
            int slash = url.LastIndexOf('/');
            string name = slash >= 0 ? url.Substring(slash + 1) : url;
            int dot = name.LastIndexOf('.');
            return dot > 0 ? name.Substring(0, dot) : name;
        }

        /// <summary>给参数加上 wts 和 w_rid，返回完整路径（含查询串）。</summary>
        public static string Sign(string path, Hashtable p)
        {
            if (!EnsureKeys()) return null;

            p["wts"] = (WtsOverride != 0 ? WtsOverride : Now()).ToString();

            string[] keys = new string[p.Count];
            int n = 0;
            foreach (object k in p.Keys) keys[n++] = k.ToString();
            Array.Sort(keys, StringComparer.Ordinal);

            StringBuilder q = new StringBuilder();
            for (int i = 0; i < keys.Length; i++)
            {
                if (i > 0) q.Append('&');
                q.Append(keys[i]).Append('=').Append(Enc(p[keys[i]].ToString()));
            }

            string query = q.ToString();
            string rid = Md5Hex(query + mixinKey);
            return path + "?" + query + "&w_rid=" + rid;
        }

        /// <summary>B 站会把值里的 !'()* 去掉再编码。</summary>
        static string Enc(string s)
        {
            StringBuilder sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c != '!' && c != '\'' && c != '(' && c != ')' && c != '*') sb.Append(c);
            }
            return Uri.EscapeDataString(sb.ToString());
        }

        public static string Md5Hex(string s)
        {
            byte[] data = Encoding.UTF8.GetBytes(s);
            System.Security.Cryptography.MD5CryptoServiceProvider md5 =
                new System.Security.Cryptography.MD5CryptoServiceProvider();
            byte[] h = md5.ComputeHash(data);
            StringBuilder sb = new StringBuilder(32);
            for (int i = 0; i < h.Length; i++) sb.Append(h[i].ToString("x2"));
            return sb.ToString();
        }

        public static string Mixin { get { return mixinKey; } }
    }
}
