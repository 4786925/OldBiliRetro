using System;

namespace OldBiliRetro.Crypto
{
    /// <summary>
    /// 大整数：小端 uint[] 表示。
    /// 只实现 TLS 握手用得到的：加、减、比、乘、取模、模幂。
    /// 取模用"移位减"（二进制长除法），慢但正确；握手只做 18 次模乘，
    /// HD2 上大约几十毫秒，完全够用。
    /// </summary>
    public static class BigNum
    {
        public static uint[] FromBytes(byte[] be)
        {
            int limbs = (be.Length + 3) / 4;
            uint[] r = new uint[limbs];
            int pad = limbs * 4 - be.Length;
            for (int i = 0; i < be.Length; i++)
            {
                int idx = pad + i;
                r[(limbs - 1) - idx / 4] |= (uint)be[i] << (8 * (3 - idx % 4));
            }
            return Trim(r);
        }

        public static byte[] ToBytes(uint[] a, int byteLen)
        {
            byte[] r = new byte[byteLen];
            for (int i = 0; i < byteLen; i++)
            {
                int idx = byteLen - 1 - i;
                int limb = idx / 4, sh = 8 * (idx % 4);
                r[i] = (limb < a.Length) ? (byte)(a[limb] >> sh) : (byte)0;
            }
            return r;
        }

        public static uint[] Trim(uint[] a)
        {
            int n = a.Length;
            while (n > 1 && a[n - 1] == 0) n--;
            uint[] r = new uint[n];
            Array.Copy(a, 0, r, 0, n);
            return r;
        }

        public static int Cmp(uint[] a, uint[] b)
        {
            int la = Len(a), lb = Len(b);
            if (la != lb) return la < lb ? -1 : 1;
            for (int i = la - 1; i >= 0; i--)
                if (a[i] != b[i]) return a[i] < b[i] ? -1 : 1;
            return 0;
        }

        static int Len(uint[] a)
        {
            int n = a.Length;
            while (n > 1 && a[n - 1] == 0) n--;
            return n;
        }

        public static uint[] Add(uint[] a, uint[] b)
        {
            int n = Math.Max(a.Length, b.Length) + 1;
            uint[] r = new uint[n];
            ulong c = 0;
            for (int i = 0; i < n; i++)
            {
                ulong s = c;
                if (i < a.Length) s += a[i];
                if (i < b.Length) s += b[i];
                r[i] = (uint)s;
                c = s >> 32;
            }
            return Trim(r);
        }

        /// <summary>a - b，要求 a >= b。</summary>
        public static uint[] Sub(uint[] a, uint[] b)
        {
            int n = Math.Max(a.Length, b.Length);
            uint[] r = new uint[n];
            long borrow = 0;
            for (int i = 0; i < n; i++)
            {
                long d = (i < a.Length ? (long)a[i] : 0) - (i < b.Length ? (long)b[i] : 0) - borrow;
                if (d < 0) { d += 1L << 32; borrow = 1; } else borrow = 0;
                r[i] = (uint)d;
            }
            return Trim(r);
        }

        public static uint[] Mul(uint[] a, uint[] b)
        {
            int la = Len(a), lb = Len(b);
            uint[] r = new uint[la + lb + 1];
            for (int i = 0; i < la; i++)
            {
                ulong carry = 0;
                ulong ai = a[i];
                for (int j = 0; j < lb; j++)
                {
                    ulong t = ai * b[j] + r[i + j] + carry;
                    r[i + j] = (uint)t;
                    carry = t >> 32;
                }
                // 末位进位必须继续往上传播，否则 4096 位这种大数会静默溢出
                int k = i + lb;
                ulong sum = (ulong)r[k] + carry;
                r[k] = (uint)sum;
                while ((sum >> 32) != 0 && k + 1 < r.Length)
                {
                    k++;
                    sum = (ulong)r[k] + 1;
                    r[k] = (uint)sum;
                }
            }
            return Trim(r);
        }

        public static int BitLen(uint[] a)
        {
            int n = Len(a);
            uint top = a[n - 1];
            int bits = 32;
            while (bits > 1 && (top & 0x80000000) == 0) { top <<= 1; bits--; }
            return (n - 1) * 32 + bits;
        }

        static int GetBit(uint[] a, int i)
        {
            int limb = i / 32;
            if (limb >= a.Length) return 0;
            return (int)((a[limb] >> (i % 32)) & 1);
        }

        /// <summary>a -= b，原地修改，要求 a.Length >= b.Length。</summary>
        static void SubInPlace(uint[] a, uint[] b)
        {
            long borrow = 0;
            for (int i = 0; i < a.Length; i++)
            {
                long d = (long)a[i] - (i < b.Length ? b[i] : 0) - borrow;
                if (d < 0) { d += 1L << 32; borrow = 1; } else borrow = 0;
                a[i] = (uint)d;
            }
        }

        /// <summary>a mod m（m > 0），二进制长除法。</summary>
        public static uint[] Mod(uint[] a, uint[] m)
        {
            if (Cmp(a, m) < 0) return Trim(a);

            int ml = Len(m);
            // r 固定为 ml+1 个 limb，绝不 Trim：否则左移的进位会被丢掉
            uint[] r = new uint[ml + 1];
            uint[] mm = new uint[ml + 1];
            Array.Copy(m, 0, mm, 0, ml);

            int bits = BitLen(a);
            for (int i = bits - 1; i >= 0; i--)
            {
                uint carry = 0;
                for (int k = 0; k < r.Length; k++)
                {
                    uint nc = r[k] >> 31;
                    r[k] = (r[k] << 1) | carry;
                    carry = nc;
                }
                if (GetBit(a, i) != 0) r[0] |= 1;
                if (Cmp(r, mm) >= 0) SubInPlace(r, mm);
            }
            return Trim(r);
        }

        // ---------------- Montgomery（模幂专用，比二进制除法快几十倍）

        static uint InvMod2_32(uint a)
        {
            // a 为奇数：牛顿迭代求 a^-1 mod 2^32
            uint x = 1;
            for (int i = 0; i < 5; i++) unchecked { x = x * (2 - a * x); }
            return unchecked(0u - x);   // -a^-1 mod 2^32
        }

        static void AddCarry(uint[] t, int pos, ulong v)
        {
            int k = pos;
            while (v != 0 && k < t.Length)
            {
                ulong s = (ulong)t[k] + v;
                t[k] = (uint)s;
                v = s >> 32;
                k++;
            }
        }

        /// <summary>t = a*b*R^-1 mod m，要求 a,b 已 < m，m 为奇数。</summary>
        public static uint[] MontMul(uint[] a, uint[] b, uint[] m, uint m0inv)
        {
            int n = m.Length;
            uint[] t = new uint[n + 2];
            for (int i = 0; i < n; i++)
            {
                ulong carry = 0;
                uint bi = (i < b.Length) ? b[i] : 0u;
                for (int j = 0; j < n; j++)
                {
                    uint aj = (j < a.Length) ? a[j] : 0u;
                    ulong s = (ulong)aj * bi + t[j] + carry;
                    t[j] = (uint)s;
                    carry = s >> 32;
                }
                AddCarry(t, n, carry);

                uint u = unchecked(t[0] * m0inv);
                carry = 0;
                for (int j = 0; j < n; j++)
                {
                    ulong s = (ulong)u * m[j] + t[j] + carry;
                    t[j] = (uint)s;
                    carry = s >> 32;
                }
                AddCarry(t, n, carry);

                for (int j = 0; j < n + 1; j++) t[j] = t[j + 1];
                t[n + 1] = 0;
            }

            uint[] r = new uint[n];
            Array.Copy(t, r, n);
            if (t[n] != 0 || Cmp(r, m) >= 0) r = Sub(r, m);
            return Trim(r);
        }

        /// <summary>Montgomery 上下文：同一个模数上反复做乘法和模幂时用它。</summary>
        public class MontCtx
        {
            public uint[] M;
            public uint M0Inv;
            public uint[] R2;
            int n;

            public MontCtx(uint[] modulus)
            {
                M = modulus;
                n = modulus.Length;
                M0Inv = InvMod2_32(M[0]);
                uint[] x = new uint[2 * n + 2];
                x[2 * n] = 1;
                R2 = Mod(x, M);
            }

            public uint[] Mul(uint[] a, uint[] b) { return MontMul(a, b, M, M0Inv); }

            public uint[] One()
            {
                uint[] o = new uint[n];
                o[0] = 1;
                return o;
            }

            public uint[] ToMont(uint[] a) { return MontMul(a, R2, M, M0Inv); }

            public uint[] FromMont(uint[] a) { return MontMul(a, One(), M, M0Inv); }

            /// <summary>base 和返回值都在普通域；内部在 Montgomery 域里算。</summary>
            public uint[] Exp(uint[] b, uint[] e)
            {
                uint[] baseM = ToMont(b);
                uint[] acc = ToMont(One());
                int bits = BitLen(e);
                for (int i = bits - 1; i >= 0; i--)
                {
                    acc = MontMul(acc, acc, M, M0Inv);
                    if (GetBit(e, i) != 0) acc = MontMul(acc, baseM, M, M0Inv);
                }
                return FromMont(acc);
            }
        }

        /// <summary>b^e mod m，用 Montgomery 归约。m 必须是奇数（RSA 模数一定满足）。</summary>
        public static uint[] ModExpMont(uint[] b, uint[] e, uint[] m)
        {
            if ((m[0] & 1) == 0) return ModExp(b, e, m);   // 偶数模数退回慢路径

            int n = m.Length;
            uint m0inv = InvMod2_32(m[0]);

            // R2 = 2^(64n) mod m
            uint[] x = new uint[2 * n + 2];
            x[2 * n] = 1;
            uint[] r2 = Mod(x, m);
            uint[] one = new uint[n];
            one[0] = 1;
            uint[] oneMont = MontMul(r2, one, m, m0inv);   // R mod m

            uint[] baseM = MontMul(Mod(b, m), r2, m, m0inv);
            uint[] acc = oneMont;

            int bits = BitLen(e);
            for (int i = bits - 1; i >= 0; i--)
            {
                acc = MontMul(acc, acc, m, m0inv);
                if (GetBit(e, i) != 0) acc = MontMul(acc, baseM, m, m0inv);
            }
            return MontMul(acc, one, m, m0inv);
        }

        /// <summary>b^e mod m，平方-乘（从最高位起）。</summary>
        public static uint[] ModExp(uint[] b, uint[] e, uint[] m)
        {
            uint[] result = new uint[] { 1 };
            uint[] bs = Mod(b, m);
            int bits = BitLen(e);
            for (int i = bits - 1; i >= 0; i--)
            {
                result = Mod(Mul(result, result), m);   // 平方
                if (GetBit(e, i) != 0)
                    result = Mod(Mul(result, bs), m);   // 乘底数
            }
            return result;
        }
    }
}
