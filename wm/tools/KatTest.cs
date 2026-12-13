using System;
using System.Text;
using OldBiliRetro.Crypto;

namespace OldBiliRetro.Tools
{
    /// <summary>已知答案测试：拿 NIST / RFC 的标准向量验自己写的加密件。</summary>
    static class KatTest
    {
        static int pass, fail;

        static void Check(string name, string got, string want)
        {
            bool ok = string.Equals(got, want, StringComparison.OrdinalIgnoreCase);
            Console.WriteLine((ok ? "PASS " : "FAIL ") + name);
            if (!ok)
            {
                Console.WriteLine("   got : " + got);
                Console.WriteLine("   want: " + want);
                fail++;
            }
            else pass++;
        }

        static string Hex(byte[] b)
        {
            StringBuilder sb = new StringBuilder();
            foreach (byte x in b) sb.Append(x.ToString("x2"));
            return sb.ToString();
        }

        static byte[] H(string s)
        {
            byte[] r = new byte[s.Length / 2];
            for (int i = 0; i < r.Length; i++)
                r[i] = (byte)Convert.ToInt32(s.Substring(i * 2, 2), 16);
            return r;
        }

        static byte[] U(string s) { return Encoding.UTF8.GetBytes(s); }

        static void Main()
        {
            Console.WriteLine("=== SHA-256 ===");
            Check("sha256('')", Hex(Sha256.Hash(U(""))),
                "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855");
            Check("sha256('abc')", Hex(Sha256.Hash(U("abc"))),
                "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad");
            Check("sha256(448bit)", Hex(Sha256.Hash(U("abcdbcdecdefdefgefghfghighijhijkijkljklmklmnlmnomnopnopq"))),
                "248d6a61d20638b8e5c026930c3e6039a33ce45964ff2167f6ecedd419db06c1");

            Console.WriteLine("=== HMAC-SHA256 (RFC 4231 case 2) ===");
            Check("hmac-sha256", Hex(Hmac.Hash256(U("Jefe"), U("what do ya want for nothing?"))),
                "5bdcc146bf60754e6a042426089575c75a003f089d2739839dec58b964ec3843");

            Console.WriteLine("=== SHA-512 / SHA-384 ===");
            Check("sha512('abc')", Hex(Sha512.Hash512(U("abc"))),
                "ddaf35a193617abacc417349ae20413112e6fa4e89a97ea20a9eeee64b55d39a"
              + "2192992a274fc1a836ba3c23a3feebbd454d4423643ce80e2a9ac94fa54ca49f");
            Check("sha384('abc')", Hex(Sha512.Hash384(U("abc"))),
                "cb00753f45a35e8bb5a03d699ac65007272c32ab0eded1631a8b605a43ff5bed"
              + "8086072ba1e7cc2358baeca134c825a7");

            Console.WriteLine("=== HMAC-SHA1 (RFC 2202 case 1) ===");
            byte[] k20 = new byte[20];
            for (int i = 0; i < 20; i++) k20[i] = 0x0b;
            Check("hmac-sha1", Hex(Hmac.Hash1(k20, U("Hi There"))),
                "b617318655057264e28bc0b6fb378c8ef146be00");

            Console.WriteLine("=== AES-128-GCM（NIST 测试向量）===");
            {
                byte[] k0 = new byte[16];
                byte[] iv0 = new byte[12];
                byte[] tag0;
                byte[] c0 = Gcm.Seal(k0, iv0, new byte[0], new byte[0], out tag0);
                Check("gcm tag (empty pt)", Hex(tag0), "58e2fccefa7e3061367f1d57a4e7455a");

                byte[] pt1 = new byte[16];
                byte[] tag1;
                byte[] c1 = Gcm.Seal(k0, iv0, new byte[0], pt1, out tag1);
                Check("gcm ct (16B)", Hex(c1), "0388dace60b6a392f328c2b971b2fe78");
                Check("gcm tag (16B)", Hex(tag1), "ab6e47d42cec13bdf53a67b21257bddf");

                // 往返
                byte[] key2 = new byte[16];
                for (int i = 0; i < 16; i++) key2[i] = (byte)(i * 7 + 1);
                byte[] nonce2 = new byte[12];
                for (int i = 0; i < 12; i++) nonce2[i] = (byte)(i * 3 + 5);
                byte[] aad2 = { 1, 2, 3, 4, 5 };
                byte[] msg = new byte[100];
                for (int i = 0; i < msg.Length; i++) msg[i] = (byte)(i * 11);
                byte[] tg;
                byte[] ct = Gcm.Seal(key2, nonce2, aad2, msg, out tg);
                byte[] back;
                bool okOpen = Gcm.Open(key2, nonce2, aad2, ct, tg, out back);
                bool same = okOpen && back.Length == msg.Length;
                if (same) for (int i = 0; i < msg.Length; i++) if (back[i] != msg[i]) { same = false; break; }
                Check("gcm roundtrip", same ? "ok" : "fail", "ok");

                byte[] bad = (byte[])tg.Clone(); bad[0] ^= 1;
                byte[] dummy;
                Check("gcm reject tampered", Gcm.Open(key2, nonce2, aad2, ct, bad, out dummy) ? "accepted" : "rejected", "rejected");
            }

            Console.WriteLine("=== WBI 签名（与 Python 参考实现对拍）===");
            {
                OldBiliRetro.Wbi.UseTestKey("ea1db124af3c7062474693fa704f4ff8");
                OldBiliRetro.Wbi.WtsOverride = 1796715021;
                System.Collections.Hashtable q = new System.Collections.Hashtable();
                q["bvid"] = "BV1xx411c7mD"; q["cid"] = "123456"; q["qn"] = "32";
                q["fnval"] = "1"; q["fourk"] = "0"; q["platform"] = "pc";
                string signed = OldBiliRetro.Wbi.Sign("/x/player/wbi/playurl", q);
                string want = "/x/player/wbi/playurl?bvid=BV1xx411c7mD&cid=123456&fnval=1&fourk=0"
                            + "&platform=pc&qn=32&wts=1796715021&w_rid=2e429bb9970eae72aab251945fe6bfdf";
                Check("wbi sign", signed, want);
                OldBiliRetro.Wbi.WtsOverride = 0;
            }

            Console.WriteLine("=== TLS 1.2 PRF ===");
            byte[] secret = H("9bbe436ba940f017b17652849a71db35");
            byte[] seed = H("a0ba9f936cda311827a6f796ffd5198c");
            byte[] prf = TlsPrf.Prf(secret, "test label", seed, 100);
            Check("prf(100B)[0..32]", Hex(prf).Substring(0, 64),
                "e3f229ba727be17b8d122620557cd453c2aab21d07c3d495329b52d4e61edb5a");
            Console.WriteLine("   prf[32..64] = " + Hex(prf).Substring(64, 64));

            Console.WriteLine("=== AES-128-CBC (FIPS-197 + 系统实现) ===");
            try
            {
                byte[] key = H("000102030405060708090a0b0c0d0e0f");
                byte[] iv = H("00000000000000000000000000000000");
                byte[] pt = H("00112233445566778899aabbccddeeff");
                System.Security.Cryptography.RijndaelManaged aes = new System.Security.Cryptography.RijndaelManaged();
                aes.KeySize = 128; aes.BlockSize = 128; aes.Mode = System.Security.Cryptography.CipherMode.ECB;
                aes.Padding = System.Security.Cryptography.PaddingMode.None;
                aes.Key = key;
                byte[] ct = aes.CreateEncryptor().TransformFinalBlock(pt, 0, pt.Length);
                Check("aes128-ecb block", Hex(ct), "69c4e0d86a7b0430d8cdb78070b4c55a");
            }
            catch (Exception e) { Console.WriteLine("FAIL aes : " + e.GetType().Name); fail++; }

            Console.WriteLine("=== RSA PKCS#1 v1.5 / SHA-256（4096 位）===");
            try
            {
                System.Security.Cryptography.RSACryptoServiceProvider rsa4 =
                    new System.Security.Cryptography.RSACryptoServiceProvider(4096);
                byte[] m4 = U("OldBiliRetro rsa4096");
                byte[] h4 = Sha256.Hash(m4);
                byte[] s4 = rsa4.SignHash(h4, "2.16.840.1.101.3.4.2.1");
                System.Security.Cryptography.RSAParameters p4 = rsa4.ExportParameters(false);
                bool ok4 = Rsa.VerifySha256(p4.Modulus, p4.Exponent, s4, h4);
                Console.WriteLine((ok4 ? "PASS " : "FAIL ") + "rsa verify (4096-bit)  modulus=" + p4.Modulus.Length + "B");
                if (!ok4) fail++; else pass++;
            }
            catch (Exception e) { Console.WriteLine("FAIL rsa4096 : " + e.GetType().Name); fail++; }

            Console.WriteLine("=== 大整数 ===");
            Check("bignum mul",
                Hex(BigNum.ToBytes(BigNum.Mul(
                    BigNum.FromBytes(H("0102030405060708")),
                    BigNum.FromBytes(H("0f0e0d0c0b0a0908"))), 16)),
                "000f2c568cce196dc99e6d36fcbf8040");
            Check("bignum modexp",
                Hex(BigNum.ToBytes(BigNum.ModExp(
                    BigNum.FromBytes(H("02")),
                    BigNum.FromBytes(H("0a")),
                    BigNum.FromBytes(H("0ff1"))), 2)),
                "0400");

            Console.WriteLine("=== RSA PKCS#1 v1.5 / SHA-256（真密钥）===");
            try
            {
                System.Security.Cryptography.RSACryptoServiceProvider rsa =
                    new System.Security.Cryptography.RSACryptoServiceProvider(2048);
                byte[] msg = U("OldBiliRetro handshake test");
                byte[] h = Sha256.Hash(msg);
                byte[] sig = rsa.SignHash(h, "2.16.840.1.101.3.4.2.1");
                System.Security.Cryptography.RSAParameters p = rsa.ExportParameters(false);

                bool ok = Rsa.VerifySha256(p.Modulus, p.Exponent, sig, h);
                Console.WriteLine((ok ? "PASS " : "FAIL ") + "rsa verify (2048-bit)");
                if (!ok) fail++; else pass++;

                byte[] bad = (byte[])sig.Clone();
                bad[100] ^= 0x01;
                bool ok2 = Rsa.VerifySha256(p.Modulus, p.Exponent, bad, h);
                Console.WriteLine((!ok2 ? "PASS " : "FAIL ") + "rsa reject tampered");
                if (ok2) fail++; else pass++;

                byte[] h2 = Sha256.Hash(U("different message"));
                bool ok3 = Rsa.VerifySha256(p.Modulus, p.Exponent, sig, h2);
                Console.WriteLine((!ok3 ? "PASS " : "FAIL ") + "rsa reject wrong hash");
                if (ok3) fail++; else pass++;
            }
            catch (Exception e) { Console.WriteLine("FAIL rsa : " + e.GetType().Name + " " + e.Message); fail++; }

            fail += EcTests.Run();
            fail += CertTests.Run();

            Console.WriteLine();
            Console.WriteLine("pass=" + pass + " fail=" + fail);
            Environment.Exit(fail == 0 ? 0 : 1);
        }
    }
}
