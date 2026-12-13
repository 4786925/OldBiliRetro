using System;
using System.Security.Cryptography;
using OldBiliRetro.Crypto;

namespace OldBiliRetro.Tools
{
    /// <summary>
    /// P-256 的已知答案测试 + 用 Windows 的 ECDH 当独立裁判。
    /// 裁判原理：双方各算一次共享密钥 X 坐标，再比 SHA-256(X)。
    /// </summary>
    static class EcTests
    {
        static int pass, fail;

        static void Ok(string name, bool cond)
        {
            Console.WriteLine((cond ? "PASS " : "FAIL ") + name);
            if (cond) pass++; else fail++;
        }

        static bool Same(EcP256.Point a, EcP256.Point b)
        {
            return BigNum.Cmp(a.X, b.X) == 0 && BigNum.Cmp(a.Y, b.Y) == 0;
        }

        static byte[] Rnd32()
        {
            byte[] b = new byte[32];
            new RNGCryptoServiceProvider().GetBytes(b);
            b[0] &= 0x7F;
            if (b[0] == 0) b[0] = 1;
            return b;
        }

        public static int Run()
        {
            Console.WriteLine("=== P-256 ===");

            EcP256.Point g = EcP256.Generator();
            Ok("G on curve", EcP256.OnCurve(g));

            EcP256.Point g2d = EcP256.Mul(new byte[] { 2 }, g);
            EcP256.Point g2a = EcP256.AddAffine(g, g);
            Ok("2G: double == add", Same(g2d, g2a));
            Ok("2G on curve", EcP256.OnCurve(g2d));

            EcP256.Point g3 = EcP256.Mul(new byte[] { 3 }, g);
            Ok("3G: 2G+G == 3G", Same(EcP256.AddAffine(g2d, g), g3));

            // 一致性：(a+b)G == aG + bG
            byte[] a = Rnd32(), b = Rnd32();
            EcP256.Point aG = EcP256.Mul(a, g);
            EcP256.Point bG = EcP256.Mul(b, g);
            EcP256.Point abG = EcP256.AddAffine(aG, bG);
            // a+b 要按字节加
            byte[] sum = new byte[32];
            int carry = 0;
            for (int i = 31; i >= 0; i--)
            {
                int t = a[i] + b[i] + carry;
                sum[i] = (byte)t; carry = t >> 8;
            }
            Ok("(a+b)G == aG+bG", Same(abG, EcP256.Mul(sum, g)));

            // (n-1)G == -G  （n 是曲线阶，全 256 位标量乘）
            byte[] nMinus1 = EcP256.H("FFFFFFFF00000000FFFFFFFFFFFFFFFFBCE6FAADA7179E84F3B9CAC2FC632550");
            EcP256.Point negG = EcP256.Mul(nMinus1, g);
            uint[] pN = BigNum.FromBytes(EcP256.P);
            uint[] gYn = EcP256.Ctx.FromMont(g.Y);
            bool negOk = BigNum.Cmp(negG.X, g.X) == 0
                      && BigNum.Cmp(negG.Y, EcP256.Ctx.ToMont(BigNum.Sub(pN, gYn))) == 0;
            Ok("(n-1)G == -G", negOk);

            // 一串标量乘，全部必须在曲线上
            bool allOn = true;
            for (int k = 4; k <= 9; k++)
            {
                EcP256.Point pk = EcP256.Mul(new byte[] { (byte)k }, g);
                if (!EcP256.OnCurve(pk)) allOn = false;
            }
            Ok("kG (k=4..9) on curve", allOn);

            // ---- Windows 裁判：用 CNG 导出私钥标量，双方各算一次共享密钥
            try
            {
                CngKeyCreationParameters ckp = new CngKeyCreationParameters();
                ckp.ExportPolicy = CngExportPolicies.AllowPlaintextExport;
                CngKey bobKey = CngKey.Create(CngAlgorithm.ECDiffieHellmanP256, null, ckp);
                ECDiffieHellmanCng bob = new ECDiffieHellmanCng(bobKey);
                bob.KeyDerivationFunction = ECDiffieHellmanKeyDerivationFunction.Hash;
                bob.HashAlgorithm = CngAlgorithm.Sha256;

                ECParameters bobPub = bob.ExportParameters(false);
                EcP256.Point qb = EcP256.FromXY(bobPub.Q.X, bobPub.Q.Y);
                Ok("Windows 公钥在曲线上", EcP256.OnCurve(qb));

                // 导出 bob 私钥标量：EccPrivateBlob = 8字节头 + X + Y + d
                byte[] blob = bobKey.Export(CngKeyBlobFormat.EccPrivateBlob);
                byte[] d = new byte[32];
                Array.Copy(blob, blob.Length - 32, d, 0, 32);

                EcP256.Point qd = EcP256.Mul(d, g);
                EcP256.Point shared = EcP256.Mul(d, qb);
                byte[] myHash = Sha256.Hash(EcP256.ToX(shared));

                ECParameters mine = new ECParameters();
                mine.Curve = ECCurve.NamedCurves.nistP256;
                mine.Q = new ECPoint();
                mine.Q.X = EcP256.ToX(qd);
                mine.Q.Y = EcP256.ToY(qd);
                using (ECDiffieHellman alice = ECDiffieHellman.Create(mine))
                {
                    byte[] win = bob.DeriveKeyMaterial(alice.PublicKey);
                    bool same = win.Length == myHash.Length;
                    if (same)
                        for (int i2 = 0; i2 < win.Length; i2++)
                            if (win[i2] != myHash[i2]) { same = false; break; }
                    Ok("ECDH 与 Windows 一致", same);
                }
            }
            catch (Exception e)
            {
                Console.WriteLine("SKIP Windows ECDH: " + e.GetType().Name + " " + e.Message);
            }

            Console.WriteLine("  ec pass=" + pass + " fail=" + fail);
            return fail;
        }
    }
}
