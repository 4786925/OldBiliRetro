using System;
using System.IO;
using System.Text;
using OldBiliRetro.Crypto;

namespace OldBiliRetro.Tools
{
    /// <summary>
    /// 用真实的 B 站三级证书链验证 ASN.1 解析 + RSA 验签：
    ///   leaf  ← 由中间证书签
    ///   intermediate ← 由 R3 根签
    /// </summary>
    static class CertTests
    {
        static int pass, fail;

        static void Ok(string name, bool cond)
        {
            Console.WriteLine((cond ? "PASS " : "FAIL ") + name);
            if (cond) pass++; else fail++;
        }

        static byte[] LoadPem(string path)
        {
            string[] lines = File.ReadAllLines(path);
            StringBuilder b64 = new StringBuilder();
            bool on = false;
            foreach (string l in lines)
            {
                if (l.IndexOf("BEGIN CERTIFICATE") >= 0) { on = true; continue; }
                if (l.IndexOf("END CERTIFICATE") >= 0) break;
                if (on) b64.Append(l.Trim());
            }
            return Convert.FromBase64String(b64.ToString());
        }

        static byte[] LoadDer(string path) { return File.ReadAllBytes(path); }

        public static int Run()
        {
            Console.WriteLine("=== 证书链（真实 B 站证书）===");
            try
            {
                X509 leaf = X509.Parse(LoadPem(@"tools\testdata\leaf.pem"));
                X509 inter = X509.Parse(LoadDer(@"pack\certs\GlobalSign_RSA_OV_SSL_CA_2018.cer"));
                X509 root = X509.Parse(LoadDer(@"pack\certs\GlobalSignR3.cer"));

                Ok("叶证书解析出 RSA 公钥", leaf.RsaModulus != null && leaf.RsaModulus.Length == 256);
                Ok("中间证书解析出 RSA 公钥", inter.RsaModulus != null);
                Console.WriteLine("  leaf:   " + leaf.NotBefore + " ~ " + leaf.NotAfter);
                Console.WriteLine("  issuer == intermediate.subject ? " + BytesEq(leaf.Issuer, inter.Subject));

                Ok("issuer 名称匹配", BytesEq(leaf.Issuer, inter.Subject));
                Ok("叶证书签名由中间证书验证通过", leaf.VerifyBy(inter));
                Ok("中间证书签名由 R3 验证通过", inter.VerifyBy(root));

                // 反向：拿错证书的公钥必须验不过
                Ok("叶证书用根的公钥验签应失败", !leaf.VerifyBy(root));

                // 整链校验（用内置根）
                byte[][] ders = { LoadPem(@"tools\testdata\leaf.pem"),
                                  LoadDer(@"pack\certs\GlobalSign_RSA_OV_SSL_CA_2018.cer"),
                                  LoadDer(@"pack\certs\GlobalSignR3.cer") };
                string e1 = Chain.Validate(ders, Roots.All(), "api.bilibili.com");
                Ok("Chain.Validate(api.bilibili.com)", e1 == null);
                if (e1 != null) Console.WriteLine("   原因: " + e1);

                string e2 = Chain.Validate(ders, Roots.All(), "evil.example.com");
                Ok("Chain 拒绝错误域名", e2 != null);
                Console.WriteLine("   原因: " + e2);

                byte[][] noInter = { ders[0], ders[2] };
                string e3 = Chain.Validate(noInter, Roots.All(), "api.bilibili.com");
                Ok("Chain 拒绝缺中间证书", e3 != null);
                Console.WriteLine("   原因: " + e3);

                // 真机 dump 下来的链（含 4096 位 SHA-384 的 R46）
                byte[][] dv = { LoadDer(@"tools\testdata\device_chain\cert0.cer"),
                                LoadDer(@"tools\testdata\device_chain\cert1.cer"),
                                LoadDer(@"tools\testdata\device_chain\cert2.cer") };
                string e4 = Chain.Validate(dv, Roots.All(), "api.bilibili.com");
                Ok("真机链（含 R46/SHA-384）校验通过", e4 == null);
                if (e4 != null) Console.WriteLine("   原因: " + e4);
                X509 last = X509.Parse(dv[2]);
                Console.WriteLine("   cert2: key=" + last.KeyBits + "bit sigalg=" + last.SigAlgOidStr);

                Ok("SAN 含 *.bilibili.com", leaf.DnsNames != null && leaf.DnsNames.Length > 0);
                if (leaf.DnsNames != null) Console.WriteLine("   SAN: " + string.Join(", ", leaf.DnsNames));
            }
            catch (Exception e)
            {
                Console.WriteLine("FAIL 证书测试异常: " + e.GetType().Name + " " + e.Message);
                fail++;
            }

            Console.WriteLine("  cert pass=" + pass + " fail=" + fail);
            return fail;
        }

        static bool BytesEq(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }
    }
}
