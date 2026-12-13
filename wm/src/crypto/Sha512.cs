using System;

namespace OldBiliRetro.Crypto
{
    /// <summary>
    /// SHA-512 / SHA-384。SHA-384 = SHA-512 换一组 IV 再截断到 48 字节。
    /// CF 没有这两个，而 B 站的 R46 根证书是 SHA-384 签的。
    /// </summary>
    public static class Sha512
    {
        static readonly ulong[] Iv512 = {
            0x6a09e667f3bcc908UL, 0xbb67ae8584caa73bUL, 0x3c6ef372fe94f82bUL, 0xa54ff53a5f1d36f1UL,
            0x510e527fade682d1UL, 0x9b05688c2b3e6c1fUL, 0x1f83d9abfb41bd6bUL, 0x5be0cd19137e2179UL
        };

        static readonly ulong[] Iv384 = {
            0xcbbb9d5dc1059ed8UL, 0x629a292a367cd507UL, 0x9159015a3070dd17UL, 0x152fecd8f70e5939UL,
            0x67332667ffc00b31UL, 0x8eb44a8768581511UL, 0xdb0c2e0d64f98fa7UL, 0x47b5481dbefa4fa4UL
        };

        public static byte[] Hash512(byte[] data) { return Core(data, Iv512, 64); }
        public static byte[] Hash384(byte[] data) { return Core(data, Iv384, 48); }

        static byte[] Core(byte[] data, ulong[] iv, int outLen)
        {
            ulong h0 = iv[0], h1 = iv[1], h2 = iv[2], h3 = iv[3];
            ulong h4 = iv[4], h5 = iv[5], h6 = iv[6], h7 = iv[7];

            int len = data.Length;
            int padLen = ((len + 16) / 128 + 1) * 128;      // 128 位长度字段
            byte[] buf = new byte[padLen];
            Array.Copy(data, 0, buf, 0, len);
            buf[len] = 0x80;
            long bits = (long)len * 8;
            for (int i = 0; i < 8; i++) buf[padLen - 1 - i] = (byte)(bits >> (8 * i));

            ulong[] w = new ulong[80];
            for (int off = 0; off < padLen; off += 128)
            {
                for (int i = 0; i < 16; i++)
                {
                    int p = off + i * 8;
                    w[i] = ((ulong)buf[p] << 56) | ((ulong)buf[p + 1] << 48) | ((ulong)buf[p + 2] << 40)
                         | ((ulong)buf[p + 3] << 32) | ((ulong)buf[p + 4] << 24) | ((ulong)buf[p + 5] << 16)
                         | ((ulong)buf[p + 6] << 8) | buf[p + 7];
                }
                for (int i = 16; i < 80; i++)
                {
                    ulong s0 = Ror(w[i - 15], 1) ^ Ror(w[i - 15], 8) ^ (w[i - 15] >> 7);
                    ulong s1 = Ror(w[i - 2], 19) ^ Ror(w[i - 2], 61) ^ (w[i - 2] >> 6);
                    w[i] = w[i - 16] + s0 + w[i - 7] + s1;
                }

                ulong a = h0, b = h1, c = h2, d = h3, e = h4, f = h5, g = h6, h = h7;
                for (int i = 0; i < 80; i++)
                {
                    ulong S1 = Ror(e, 14) ^ Ror(e, 18) ^ Ror(e, 41);
                    ulong ch = (e & f) ^ (~e & g);
                    ulong t1 = h + S1 + ch + Sha512Const.K[i] + w[i];
                    ulong S0 = Ror(a, 28) ^ Ror(a, 34) ^ Ror(a, 39);
                    ulong maj = (a & b) ^ (a & c) ^ (b & c);
                    ulong t2 = S0 + maj;
                    h = g; g = f; f = e; e = d + t1;
                    d = c; c = b; b = a; a = t1 + t2;
                }
                h0 += a; h1 += b; h2 += c; h3 += d;
                h4 += e; h5 += f; h6 += g; h7 += h;
            }

            byte[] outb = new byte[64];
            Put(outb, 0, h0); Put(outb, 8, h1); Put(outb, 16, h2); Put(outb, 24, h3);
            Put(outb, 32, h4); Put(outb, 40, h5); Put(outb, 48, h6); Put(outb, 56, h7);

            if (outLen == 64) return outb;
            byte[] r = new byte[outLen];
            Array.Copy(outb, 0, r, 0, outLen);
            return r;
        }

        static ulong Ror(ulong x, int n) { return (x >> n) | (x << (64 - n)); }

        static void Put(byte[] b, int off, ulong v)
        {
            b[off] = (byte)(v >> 56); b[off + 1] = (byte)(v >> 48);
            b[off + 2] = (byte)(v >> 40); b[off + 3] = (byte)(v >> 32);
            b[off + 4] = (byte)(v >> 24); b[off + 5] = (byte)(v >> 16);
            b[off + 6] = (byte)(v >> 8); b[off + 7] = (byte)v;
        }
    }
}
