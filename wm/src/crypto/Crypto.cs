using System;
using System.Text;
using System.Security.Cryptography;

namespace OldBiliRetro.Crypto
{
    /// <summary>
    /// SHA-256。.NET CF 3.5 没有 SHA256Managed / HMACSHA256，只能自己写。
    /// 纯托管、无 LINQ，CF 和桌面都能跑。
    /// </summary>
    public static class Sha256
    {
        static readonly uint[] K = {
            0x428a2f98,0x71374491,0xb5c0fbcf,0xe9b5dba5,0x3956c25b,0x59f111f1,0x923f82a4,0xab1c5ed5,
            0xd807aa98,0x12835b01,0x243185be,0x550c7dc3,0x72be5d74,0x80deb1fe,0x9bdc06a7,0xc19bf174,
            0xe49b69c1,0xefbe4786,0x0fc19dc6,0x240ca1cc,0x2de92c6f,0x4a7484aa,0x5cb0a9dc,0x76f988da,
            0x983e5152,0xa831c66d,0xb00327c8,0xbf597fc7,0xc6e00bf3,0xd5a79147,0x06ca6351,0x14292967,
            0x27b70a85,0x2e1b2138,0x4d2c6dfc,0x53380d13,0x650a7354,0x766a0abb,0x81c2c92e,0x92722c85,
            0xa2bfe8a1,0xa81a664b,0xc24b8b70,0xc76c51a3,0xd192e819,0xd6990624,0xf40e3585,0x106aa070,
            0x19a4c116,0x1e376c08,0x2748774c,0x34b0bcb5,0x391c0cb3,0x4ed8aa4a,0x5b9cca4f,0x682e6ff3,
            0x748f82ee,0x78a5636f,0x84c87814,0x8cc70208,0x90befffa,0xa4506ceb,0xbef9a3f7,0xc67178f2
        };

        public static byte[] Hash(byte[] data)
        {
            uint h0 = 0x6a09e667, h1 = 0xbb67ae85, h2 = 0x3c6ef372, h3 = 0xa54ff53a;
            uint h4 = 0x510e527f, h5 = 0x9b05688c, h6 = 0x1f83d9ab, h7 = 0x5be0cd19;

            int len = data.Length;
            int padLen = ((len + 8) / 64 + 1) * 64;
            byte[] buf = new byte[padLen];
            Array.Copy(data, 0, buf, 0, len);
            buf[len] = 0x80;
            long bits = (long)len * 8;
            for (int i = 0; i < 8; i++)
                buf[padLen - 1 - i] = (byte)(bits >> (8 * i));

            uint[] w = new uint[64];
            for (int off = 0; off < padLen; off += 64)
            {
                for (int i = 0; i < 16; i++)
                    w[i] = (uint)(buf[off + i * 4] << 24 | buf[off + i * 4 + 1] << 16
                                | buf[off + i * 4 + 2] << 8 | buf[off + i * 4 + 3]);
                for (int i = 16; i < 64; i++)
                {
                    uint s0 = Ror(w[i - 15], 7) ^ Ror(w[i - 15], 18) ^ (w[i - 15] >> 3);
                    uint s1 = Ror(w[i - 2], 17) ^ Ror(w[i - 2], 19) ^ (w[i - 2] >> 10);
                    w[i] = w[i - 16] + s0 + w[i - 7] + s1;
                }

                uint a = h0, b = h1, c = h2, d = h3, e = h4, f = h5, gg = h6, h = h7;
                for (int i = 0; i < 64; i++)
                {
                    uint S1 = Ror(e, 6) ^ Ror(e, 11) ^ Ror(e, 25);
                    uint ch = (e & f) ^ (~e & gg);
                    uint t1 = h + S1 + ch + K[i] + w[i];
                    uint S0 = Ror(a, 2) ^ Ror(a, 13) ^ Ror(a, 22);
                    uint maj = (a & b) ^ (a & c) ^ (b & c);
                    uint t2 = S0 + maj;
                    h = gg; gg = f; f = e; e = d + t1;
                    d = c; c = b; b = a; a = t1 + t2;
                }
                h0 += a; h1 += b; h2 += c; h3 += d;
                h4 += e; h5 += f; h6 += gg; h7 += h;
            }

            byte[] outb = new byte[32];
            Put(outb, 0, h0); Put(outb, 4, h1); Put(outb, 8, h2); Put(outb, 12, h3);
            Put(outb, 16, h4); Put(outb, 20, h5); Put(outb, 24, h6); Put(outb, 28, h7);
            return outb;
        }

        static uint Ror(uint x, int n) { return (x >> n) | (x << (32 - n)); }

        static void Put(byte[] b, int off, uint v)
        {
            b[off] = (byte)(v >> 24); b[off + 1] = (byte)(v >> 16);
            b[off + 2] = (byte)(v >> 8); b[off + 3] = (byte)v;
        }
    }

    /// <summary>HMAC，套在任意 hash 上。CF 只有 SHA1，所以 SHA1 那条用系统实现。</summary>
    public static class Hmac
    {
        public static byte[] Hash256(byte[] key, byte[] data)
        {
            return Do(key, data, 64, true);
        }

        public static byte[] Hash1(byte[] key, byte[] data)
        {
            return Do(key, data, 64, false);
        }

        static byte[] Do(byte[] key, byte[] data, int blockSize, bool useSha256)
        {
            if (key.Length > blockSize)
                key = useSha256 ? Sha256.Hash(key) : new SHA1CryptoServiceProvider().ComputeHash(key);

            byte[] k = new byte[blockSize];
            Array.Copy(key, 0, k, 0, key.Length);

            byte[] ipad = new byte[blockSize];
            byte[] opad = new byte[blockSize];
            for (int i = 0; i < blockSize; i++)
            {
                ipad[i] = (byte)(k[i] ^ 0x36);
                opad[i] = (byte)(k[i] ^ 0x5c);
            }

            byte[] inner = Cat(ipad, data);
            byte[] innerHash = useSha256 ? Sha256.Hash(inner) : new SHA1CryptoServiceProvider().ComputeHash(inner);
            return (useSha256 ? Sha256.Hash(Cat(opad, innerHash))
                              : new SHA1CryptoServiceProvider().ComputeHash(Cat(opad, innerHash)));
        }

        public static byte[] Cat(byte[] a, byte[] b)
        {
            byte[] r = new byte[a.Length + b.Length];
            Array.Copy(a, 0, r, 0, a.Length);
            Array.Copy(b, 0, r, a.Length, b.Length);
            return r;
        }
    }

    /// <summary>TLS 1.2 PRF：P_SHA256(secret, label + seed)。</summary>
    public static class TlsPrf
    {
        public static byte[] Prf(byte[] secret, string label, byte[] seed, int outLen)
        {
            byte[] labelBytes = Encoding.UTF8.GetBytes(label);
            byte[] labelSeed = Hmac.Cat(labelBytes, seed);

            byte[] result = new byte[outLen];
            int pos = 0;
            byte[] a = labelSeed;
            while (pos < outLen)
            {
                a = Hmac.Hash256(secret, a);
                byte[] block = Hmac.Hash256(secret, Hmac.Cat(a, labelSeed));
                int n = Math.Min(block.Length, outLen - pos);
                Array.Copy(block, 0, result, pos, n);
                pos += n;
            }
            return result;
        }

        public static byte[] MasterSecret(byte[] preMaster, byte[] clientRandom, byte[] serverRandom)
        {
            byte[] seed = Hmac.Cat(clientRandom, serverRandom);
            return Prf(preMaster, "master secret", seed, 48);
        }

        public static byte[] Keys(byte[] master, byte[] serverRandom, byte[] clientRandom, int len)
        {
            byte[] seed = Hmac.Cat(serverRandom, clientRandom);
            return Prf(master, "key expansion", seed, len);
        }
    }
}
