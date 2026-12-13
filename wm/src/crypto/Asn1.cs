using System;
using System.Text;

namespace OldBiliRetro.Crypto
{
    /// <summary>
    /// 极简 DER 解析。只认 definite length，够读 X.509 用。
    /// </summary>
    public class Asn1
    {
        public byte[] Buf;
        public int Start;      // TLV 起点
        public int Tag;
        public int HeaderLen;  // tag+len+lenbytes
        public int Length;     // 内容长度
        public int End;        // 内容之后的位置

        public const int SEQ = 0x30, SET = 0x31, INTEGER = 0x02, BITSTRING = 0x03,
                         OCTETSTRING = 0x04, NULL = 0x05, OID = 0x06, UTF8 = 0x0C,
                         PRINTABLE = 0x13, IA5 = 0x16, UTCTIME = 0x17, GENTIME = 0x18,
                         BOOL = 0x01, EXPLICIT0 = 0xA0;

        public Asn1(byte[] buf, int off)
        {
            Buf = buf;
            Start = off;
            Tag = buf[off];
            int p = off + 1;
            int len = buf[p++];
            if ((len & 0x80) != 0)
            {
                int n = len & 0x7F;
                len = 0;
                for (int i = 0; i < n; i++) len = (len << 8) | buf[p++];
            }
            HeaderLen = p - off;
            Length = len;
            End = p + len;
        }

        /// <summary>内容字节。</summary>
        public byte[] Content()
        {
            byte[] r = new byte[Length];
            Array.Copy(Buf, Start + HeaderLen, r, 0, Length);
            return r;
        }

        /// <summary>整个 TLV（含头），验签要用这个。</summary>
        public byte[] Full()
        {
            byte[] r = new byte[End - Start];
            Array.Copy(Buf, Start, r, 0, r.Length);
            return r;
        }

        /// <summary>把内容当成一串 TLV 逐个子节点。</summary>
        public Asn1[] Children()
        {
            int count = 0;
            int p = Start + HeaderLen;
            while (p < End) { Asn1 t = new Asn1(Buf, p); count++; p = t.End; }
            Asn1[] r = new Asn1[count];
            p = Start + HeaderLen;
            for (int i = 0; i < count; i++) { r[i] = new Asn1(Buf, p); p = r[i].End; }
            return r;
        }

        public Asn1 Child(int index)
        {
            Asn1[] k = Children();
            if (index < 0 || index >= k.Length) return null;
            return k[index];
        }

        /// <summary>OID 转点分字符串。</summary>
        public string Oid()
        {
            byte[] c = Content();
            if (c.Length == 0) return "";
            StringBuilder sb = new StringBuilder();
            sb.Append(c[0] / 40);
            sb.Append('.');
            sb.Append(c[0] % 40);
            int v = 0;
            for (int i = 1; i < c.Length; i++)
            {
                v = (v << 7) | (c[i] & 0x7F);
                if ((c[i] & 0x80) == 0) { sb.Append('.'); sb.Append(v); v = 0; }
            }
            return sb.ToString();
        }

        public string Str()
        {
            return Encoding.UTF8.GetString(Content(), 0, Length);
        }

        public bool IsRsa()
        {
            // 1.2.840.113549.1.1.1
            return Oid() == "1.2.840.113549.1.1.1";
        }
    }

    /// <summary>只解析自签/签发链校验要用的字段。</summary>
    public class X509
    {
        public byte[] Tbs;          // tbsCertificate 整个 TLV
        public byte[] SigAlgOid;
        public string SigAlgOidStr;
        public int KeyBits;
        public byte[] Signature;    // 去掉 unused-bits 字节
        public byte[] Issuer;       // Name 原始 TLV
        public byte[] Subject;
        public string NotBefore, NotAfter;
        public byte[] RsaModulus, RsaExponent;
        public string[] DnsNames;

        public static X509 Parse(byte[] der)
        {
            Asn1 cert = new Asn1(der, 0);
            Asn1[] parts = cert.Children();       // tbs, sigAlg, sigValue
            X509 x = new X509();
            x.Tbs = parts[0].Full();

            Asn1 sigAlg = parts[1].Child(0);
            x.SigAlgOid = sigAlg.Content();
            x.SigAlgOidStr = sigAlg.Oid();

            byte[] sigBits = parts[2].Content();
            x.Signature = new byte[sigBits.Length - 1];   // 跳过 unused bits
            Array.Copy(sigBits, 1, x.Signature, 0, x.Signature.Length);

            Asn1 tbs = parts[0];
            Asn1[] f = tbs.Children();
            int i = 0;
            if (f[0].Tag == Asn1.EXPLICIT0) i = 1;        // version
            // [i]=serial, [i+1]=sigAlg, [i+2]=issuer, [i+3]=validity,
            // [i+4]=subject, [i+5]=SPKI
            x.Issuer = f[i + 2].Full();
            x.Subject = f[i + 4].Full();

            Asn1[] val = f[i + 3].Children();
            x.NotBefore = val[0].Str();
            x.NotAfter = val[1].Str();

            // subjectAltName（extensions 是 [3] EXPLICIT，在 SPKI 之后）
            for (int k = i + 6; k < f.Length; k++)
            {
                if (f[k].Tag != 0xA3) continue;
                Asn1 exts = f[k].Child(0);
                foreach (Asn1 ext in exts.Children())
                {
                    Asn1[] ee = ext.Children();
                    if (ee.Length < 2) continue;
                    if (ee[0].Oid() != "2.5.29.17") continue;
                    Asn1 san = new Asn1(ee[ee.Length - 1].Content(), 0);
                    System.Collections.ArrayList names = new System.Collections.ArrayList();
                    foreach (Asn1 gn in san.Children())
                        if (gn.Tag == 0x82) names.Add(Encoding.ASCII.GetString(gn.Content(), 0, gn.Length));
                    x.DnsNames = (string[])names.ToArray(typeof(string));
                }
            }

            Asn1 spki = f[i + 5];
            Asn1[] spkiParts = spki.Children();
            if (spkiParts[0].Child(0).IsRsa())
            {
                byte[] bits = spkiParts[1].Content();
                byte[] rsaDer = new byte[bits.Length - 1];
                Array.Copy(bits, 1, rsaDer, 0, rsaDer.Length);
                Asn1 rsa = new Asn1(rsaDer, 0);
                Asn1[] rk = rsa.Children();
                x.RsaModulus = TrimLeadingZero(rk[0].Content());
                x.RsaExponent = TrimLeadingZero(rk[1].Content());
                x.KeyBits = x.RsaModulus.Length * 8;
            }
            return x;
        }

        static byte[] TrimLeadingZero(byte[] b)
        {
            int i = 0;
            while (i < b.Length - 1 && b[i] == 0) i++;
            byte[] r = new byte[b.Length - i];
            Array.Copy(b, i, r, 0, r.Length);
            return r;
        }

        /// <summary>用签发者公钥验证这张证书的签名。</summary>
        public bool VerifyBy(X509 issuer)
        {
            if (issuer.RsaModulus == null) return false;
            byte[] hash, prefix;
            switch (SigAlgOidStr)
            {
                case "1.2.840.113549.1.1.11":                 // sha256WithRSA
                    hash = Sha256.Hash(Tbs); prefix = Rsa.Sha256Prefix; break;
                case "1.2.840.113549.1.1.12":                 // sha384WithRSA
                    hash = Sha512.Hash384(Tbs); prefix = Rsa.Sha384Prefix; break;
                case "1.2.840.113549.1.1.13":                 // sha512WithRSA
                    hash = Sha512.Hash512(Tbs); prefix = Rsa.Sha512Prefix; break;
                default:
                    return false;                              // 不认识的算法，宁可拒
            }
            return Rsa.Verify(issuer.RsaModulus, issuer.RsaExponent, Signature, hash, prefix);
        }
    }
}
