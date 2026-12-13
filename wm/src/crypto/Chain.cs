using System;

namespace OldBiliRetro.Crypto
{
    /// <summary>
    /// 证书链校验：服务器发来的链要能一路验到内置的根证书，并且叶证书的 SAN 覆盖目标域名。
    /// 不依赖设备证书库（WM 的根证书库太老，装不进去）。
    /// </summary>
    public static class Chain
    {
        public static TlsClient.Logger Log = delegate { };

        /// <summary>返回 null 表示通过，否则返回失败原因。</summary>
        public static string Validate(byte[][] ders, byte[][] rootDers, string host)
        {
            if (ders == null || ders.Length == 0) return "no certificate";

            X509[] chain = new X509[ders.Length];
            for (int i = 0; i < ders.Length; i++)
                chain[i] = X509.Parse(ders[i]);

            foreach (X509 cc in chain) Chain.Log("  链: key=" + cc.KeyBits + "bit sigalg=" + cc.SigAlgOidStr);

            X509[] roots = new X509[rootDers.Length];
            for (int i = 0; i < rootDers.Length; i++)
                roots[i] = X509.Parse(rootDers[i]);

            // 1) 域名
            if (!HostMatch(chain[0], host)) return "hostname mismatch: " + host;

            // 2) 逐级验签：从叶开始，找签发者（链里的下一张，或内置根）
            X509 cur = chain[0];
            int guard = 0;
            while (guard++ < 8)
            {
                X509 issuer = FindIssuer(cur, chain, roots);
                if (issuer == null) return "no issuer for [" + SubjectHint(cur) + "]";

                if (!cur.VerifyBy(issuer))
                    return "bad signature at [" + SubjectHint(cur) + "]";

                // 签发者是内置根 -> 到头了
                if (IsRoot(issuer, roots)) return null;

                cur = issuer;
            }
            return "chain too long";
        }

        static bool IsRoot(X509 c, X509[] roots)
        {
            for (int i = 0; i < roots.Length; i++)
                if (Eq(c.Subject, roots[i].Subject)) return true;
            return false;
        }

        static X509 FindIssuer(X509 c, X509[] chain, X509[] roots)
        {
            for (int i = 0; i < chain.Length; i++)
                if (!ReferenceEquals(chain[i], c) && Eq(chain[i].Subject, c.Issuer)) return chain[i];
            for (int i = 0; i < roots.Length; i++)
                if (Eq(roots[i].Subject, c.Issuer)) return roots[i];
            return null;
        }

        static bool Eq(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        /// <summary>host 是否被叶证书的 SAN 覆盖（支持 *.example.com 通配）。</summary>
        public static bool HostMatch(X509 leaf, string host)
        {
            if (leaf.DnsNames == null) return false;
            host = host.ToLower();
            for (int i = 0; i < leaf.DnsNames.Length; i++)
            {
                string n = leaf.DnsNames[i].ToLower();
                if (n == host) return true;
                if (n.StartsWith("*."))
                {
                    string suffix = n.Substring(1);            // ".bilibili.com"
                    if (host.EndsWith(suffix))
                    {
                        // 通配只覆盖一级：api.bilibili.com 可以，a.b.bilibili.com 不行
                        string left = host.Substring(0, host.Length - suffix.Length);
                        if (left.Length > 0 && left.IndexOf('.') < 0) return true;
                    }
                }
            }
            return false;
        }

        static string SubjectHint(X509 c)
        {
            // 不打全名，够定位就行
            return c.RsaModulus == null ? "?" : ("rsa" + c.RsaModulus.Length * 8);
        }
    }
}
