using System;

namespace OldBiliRetro.Crypto
{
    /// <summary>
    /// NIST P-256 (secp256r1) 上的 ECDH。
    ///
    /// 性能关键：所有点坐标都以 **Montgomery 域**（aR mod p）保存，
    /// 域乘 = 一次 MontMul（~200 次 32 位乘），而不是"先乘再二进制长除"（~4000 次）。
    /// 只有进出接口时才普通域↔Montgomery 域转换。
    /// </summary>
    public static class EcP256
    {
        public static readonly byte[] P = H("FFFFFFFF00000001000000000000000000000000FFFFFFFFFFFFFFFFFFFFFFFF");
        public static readonly byte[] A = H("FFFFFFFF00000001000000000000000000000000FFFFFFFFFFFFFFFFFFFFFFFC");
        public static readonly byte[] B = H("5AC635D8AA3A93E7B3EBBD55769886BC651D06B0CC53B0F63BCE3C3E27D2604B");
        public static readonly byte[] GX = H("6B17D1F2E12C4247F8BCE6E563A440F277037D812DEB33A0F4A13945D898C296");
        public static readonly byte[] GY = H("4FE342E2FE1A7F9B8EE7EB4A7C0F9E162BCE33576B315ECECBB6406837BF51F5");

        public struct Point
        {
            public uint[] X, Y;      // Montgomery 域
            public bool Infinity;
        }

        public static byte[] H(string hex)
        {
            byte[] r = new byte[hex.Length / 2];
            for (int i = 0; i < r.Length; i++)
                r[i] = (byte)Convert.ToInt32(hex.Substring(i * 2, 2), 16);
            return r;
        }

        // ---------------- Montgomery 上下文（懒初始化）
        static BigNum.MontCtx ctx;
        static uint[] pNorm;

        public static BigNum.MontCtx Ctx
        {
            get
            {
                if (ctx == null)
                {
                    pNorm = BigNum.FromBytes(P);
                    ctx = new BigNum.MontCtx(pNorm);
                }
                return ctx;
            }
        }

        static uint[] Bm, Am, C3, C4, C8;

        static void Consts()
        {
            if (Bm != null) return;
            BigNum.MontCtx c = Ctx;
            Bm = c.ToMont(BigNum.FromBytes(B));
            Am = c.ToMont(BigNum.FromBytes(A));
            C3 = c.ToMont(Small(3));
            C4 = c.ToMont(Small(4));
            C8 = c.ToMont(Small(8));
        }

        static uint[] Small(int v) { return BigNum.FromBytes(new byte[] { (byte)v }); }

        // ---------------- 域运算（参数都是 Montgomery 域）
        static uint[] Add(uint[] x, uint[] y)
        {
            uint[] s = BigNum.Add(x, y);
            if (BigNum.Cmp(s, pNorm) >= 0) s = BigNum.Sub(s, pNorm);
            return s;
        }

        static uint[] Sub(uint[] x, uint[] y)
        {
            if (BigNum.Cmp(x, y) >= 0) return BigNum.Sub(x, y);
            return BigNum.Sub(BigNum.Add(x, pNorm), y);
        }

        static uint[] Mul(uint[] x, uint[] y) { return Ctx.Mul(x, y); }

        // ---------------- 点
        public static Point Generator()
        {
            Consts();
            Point g = new Point();
            g.X = Ctx.ToMont(BigNum.FromBytes(GX));
            g.Y = Ctx.ToMont(BigNum.FromBytes(GY));
            return g;
        }

        /// <summary>从普通域的 X/Y 构造点（内部转 Montgomery）。</summary>
        public static Point FromXY(byte[] x, byte[] y)
        {
            Consts();
            Point p = new Point();
            p.X = Ctx.ToMont(BigNum.FromBytes(x));
            p.Y = Ctx.ToMont(BigNum.FromBytes(y));
            return p;
        }

        /// <summary>取出普通域的 X（32 字节）。</summary>
        public static byte[] ToX(Point p)
        {
            return BigNum.ToBytes(Ctx.FromMont(p.X), 32);
        }

        /// <summary>取出普通域的 Y（32 字节）。</summary>
        public static byte[] ToY(Point p)
        {
            return BigNum.ToBytes(Ctx.FromMont(p.Y), 32);
        }

        public static bool OnCurve(Point pt)
        {
            Consts();
            if (pt.Infinity) return true;
            uint[] y2 = Mul(pt.Y, pt.Y);
            uint[] x3 = Mul(Mul(pt.X, pt.X), pt.X);
            uint[] rhs = Add(Add(x3, Mul(Am, pt.X)), Bm);
            return BigNum.Cmp(y2, rhs) == 0;
        }

        // ---------------- Jacobian（同样是 Montgomery 域）
        public struct Jac { public uint[] X, Y, Z; }

        public static Jac FromAffine(Point p)
        {
            Jac j;
            j.X = p.X; j.Y = p.Y; j.Z = Ctx.ToMont(Small(1));
            return j;
        }

        public static Jac Double(Jac q)
        {
            Consts();
            uint[] delta = Mul(q.Z, q.Z);
            uint[] gamma = Mul(q.Y, q.Y);
            uint[] beta = Mul(q.X, gamma);
            uint[] alpha = Mul(C3, Mul(Sub(q.X, delta), Add(q.X, delta)));
            uint[] beta4 = Mul(C4, beta);

            Jac r;
            r.X = Sub(Mul(alpha, alpha), Add(beta4, beta4));
            r.Z = Sub(Sub(Mul(Add(q.Y, q.Z), Add(q.Y, q.Z)), gamma), delta);
            uint[] g2 = Mul(gamma, gamma);
            r.Y = Sub(Mul(alpha, Sub(beta4, r.X)), Mul(C8, g2));
            return r;
        }

        public static Jac Add(Jac q, Jac r)
        {
            if (IsInf(q)) return r;
            if (IsInf(r)) return q;

            uint[] z1z1 = Mul(q.Z, q.Z);
            uint[] z2z2 = Mul(r.Z, r.Z);
            uint[] u1 = Mul(q.X, z2z2);
            uint[] u2 = Mul(r.X, z1z1);
            uint[] s1 = Mul(Mul(q.Y, r.Z), z2z2);
            uint[] s2 = Mul(Mul(r.Y, q.Z), z1z1);

            if (BigNum.Cmp(u1, u2) == 0)
            {
                if (BigNum.Cmp(s1, s2) != 0)
                {
                    Jac inf; inf.X = Ctx.ToMont(Small(0)); inf.Y = Ctx.ToMont(Small(1)); inf.Z = Ctx.ToMont(Small(0));
                    return inf;
                }
                return Double(q);
            }

            uint[] h = Sub(u2, u1);
            uint[] rr = Sub(s2, s1);
            uint[] h2 = Mul(h, h);
            uint[] h3 = Mul(h2, h);
            uint[] u1h2 = Mul(u1, h2);

            Jac o;
            o.X = Sub(Sub(Mul(rr, rr), h3), Add(u1h2, u1h2));
            o.Y = Sub(Mul(rr, Sub(u1h2, o.X)), Mul(s1, h3));
            o.Z = Mul(Mul(q.Z, r.Z), h);
            return o;
        }

        static bool IsInf(Jac j)
        {
            if (j.Z == null) return true;
            return BigNum.Cmp(Ctx.FromMont(j.Z), Small(0)) == 0;
        }

        public static Point ToAffine(Jac j)
        {
            Point o = new Point();
            if (IsInf(j)) { o.Infinity = true; return o; }

            // 转回普通域，用普通域做一次求逆
            uint[] zn = Ctx.FromMont(j.Z);
            uint[] xn = Ctx.FromMont(j.X);
            uint[] yn = Ctx.FromMont(j.Y);

            uint[] pm2 = BigNum.Sub(pNorm, Small(2));
            uint[] zinv = Ctx.Exp(zn, pm2);
            uint[] zinv2 = BigNum.Mod(BigNum.Mul(zinv, zinv), pNorm);
            uint[] zinv3 = BigNum.Mod(BigNum.Mul(zinv2, zinv), pNorm);

            o.X = Ctx.ToMont(BigNum.Mod(BigNum.Mul(xn, zinv2), pNorm));
            o.Y = Ctx.ToMont(BigNum.Mod(BigNum.Mul(yn, zinv3), pNorm));
            return o;
        }

        /// <summary>k * pt（返回 Montgomery 域的点）。</summary>
        public static Point Mul(byte[] k, Point pt)
        {
            Consts();
            uint[] kk = BigNum.FromBytes(k);
            Jac acc;
            acc.X = Ctx.ToMont(Small(0));
            acc.Y = Ctx.ToMont(Small(1));
            acc.Z = Ctx.ToMont(Small(0));
            Jac baseJ = FromAffine(pt);

            int bits = BigNum.BitLen(kk);
            for (int i = bits - 1; i >= 0; i--)
            {
                acc = Double(acc);
                if (((kk[i / 32] >> (i % 32)) & 1) != 0) acc = Add(acc, baseJ);
            }
            return ToAffine(acc);
        }

        public static Point AddAffine(Point a1, Point b1)
        {
            Consts();
            return ToAffine(Add(FromAffine(a1), FromAffine(b1)));
        }
    }
}
