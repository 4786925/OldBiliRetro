using System;

namespace OldBiliRetro.Crypto
{
    /// <summary>
    /// AES-128-GCM（TLS 1.2 的 0xC02F 套件需要）。
    /// CF 没有 GCM，自己用 AES-ECB 做 CTR 再配 GHASH。
    /// GHASH 目前是逐位实现（正确优先），大流量下还可以换成 4 位查表加速。
    /// </summary>
    public static class Gcm
    {
        public static byte[] AesBlock(byte[] key, byte[] block)
        {
            System.Security.Cryptography.RijndaelManaged aes =
                new System.Security.Cryptography.RijndaelManaged();
            aes.KeySize = 128;
            aes.BlockSize = 128;
            aes.Mode = System.Security.Cryptography.CipherMode.ECB;
            aes.Padding = System.Security.Cryptography.PaddingMode.None;
            aes.Key = key;
            return aes.CreateEncryptor().TransformFinalBlock(block, 0, 16);
        }

        static void Xor(byte[] a, byte[] b) { for (int i = 0; i < 16; i++) a[i] ^= b[i]; }

        // ---------------- GHASH 查表加速
        // 逐位实现是 128 次/块，太慢（7.5MB 要几分钟）。改成一次处理 8 位：
        //   Z = (Z >> 8) ⊕ R8[移出的字节]   再  Z ^= T8[输入的字节]
        // T8[b] = b·H，R8[b] = 右移 8 位后的归约补偿，都按 H 缓存。
        static byte[] tblH;
        static byte[][] T8;
        static byte[][] R8;

        static void Shift1(byte[] v)
        {
            bool lsb = (v[15] & 1) != 0;
            for (int k = 15; k > 0; k--) v[k] = (byte)((v[k] >> 1) | ((v[k - 1] & 1) << 7));
            v[0] >>= 1;
            if (lsb) v[0] ^= 0xE1;
        }

        static void BuildTables(byte[] h)
        {
            if (tblH != null)
            {
                bool same = true;
                for (int i = 0; i < 16; i++) if (tblH[i] != h[i]) { same = false; break; }
                if (same) return;
            }

            byte[][] basis = new byte[8][];
            basis[0] = (byte[])h.Clone();
            for (int k = 1; k < 8; k++) { basis[k] = (byte[])basis[k - 1].Clone(); Shift1(basis[k]); }

            T8 = new byte[256][];
            for (int b = 0; b < 256; b++)
            {
                byte[] t = new byte[16];
                // GCM 约定：字节最高位 = x^0，所以 LSB 对应的才是 x^7
                for (int k = 0; k < 8; k++)
                    if (((b >> k) & 1) != 0)
                        for (int i = 0; i < 16; i++) t[i] ^= basis[7 - k][i];
                T8[b] = t;
            }

            R8 = new byte[256][];
            for (int b = 0; b < 256; b++)
            {
                byte[] v = new byte[16];
                v[15] = (byte)b;
                for (int i = 0; i < 8; i++) Shift1(v);
                R8[b] = v;
            }
            tblH = (byte[])h.Clone();
        }

        /// <summary>z = z * H（GF(2^128)，MSB 优先，查表实现）。</summary>
        static void MulH(byte[] z, byte[] h)
        {
            BuildTables(h);
            byte[] acc = new byte[16];
            // 从最低字节往高字节累加：acc = x^8(acc) ^ (byte·H)
            for (int k = 15; k >= 0; k--)
            {
                // acc >>= 8
                byte fell = acc[15];
                for (int i = 15; i > 0; i--) acc[i] = acc[i - 1];
                acc[0] = 0;
                if (fell != 0)
                    for (int i = 0; i < 16; i++) acc[i] ^= R8[fell][i];

                byte b = z[k];
                if (b != 0)
                    for (int i = 0; i < 16; i++) acc[i] ^= T8[b][i];
            }
            Array.Copy(acc, z, 16);
        }

        static void GHashBlocks(byte[] y, byte[] h, byte[] data, int off, int len)
        {
            byte[] blk = new byte[16];
            for (int p = 0; p < len; p += 16)
            {
                Array.Clear(blk, 0, 16);
                int n = Math.Min(16, len - p);
                Array.Copy(data, off + p, blk, 0, n);
                Xor(y, blk);
                MulH(y, h);
            }
        }

        static byte[] Tag(byte[] key, byte[] nonce, byte[] aad, byte[] cipher)
        {
            byte[] h = AesBlock(key, new byte[16]);
            byte[] y = new byte[16];

            GHashBlocks(y, h, aad, 0, aad.Length);
            GHashBlocks(y, h, cipher, 0, cipher.Length);

            // 长度块：aad 位数 || 密文位数，各 64 位大端
            byte[] len = new byte[16];
            long ab = (long)aad.Length * 8, cb = (long)cipher.Length * 8;
            for (int i = 0; i < 8; i++)
            {
                len[7 - i] = (byte)(ab >> (8 * i));
                len[15 - i] = (byte)(cb >> (8 * i));
            }
            Xor(y, len);
            MulH(y, h);

            byte[] j0 = new byte[16];
            Array.Copy(nonce, 0, j0, 0, 12);
            j0[15] = 1;
            byte[] ek = AesBlock(key, j0);
            Xor(y, ek);
            return y;
        }

        /// <summary>CTR 加解密（GCM 的 counter 从 J0+1 开始）。</summary>
        static byte[] Ctr(byte[] key, byte[] nonce, byte[] data)
        {
            byte[] ctr = new byte[16];
            Array.Copy(nonce, 0, ctr, 0, 12);
            ctr[15] = 1;
            byte[] outp = new byte[data.Length];
            for (int p = 0; p < data.Length; p += 16)
            {
                // ctr++
                for (int i = 15; i >= 12; i--) { ctr[i]++; if (ctr[i] != 0) break; }
                byte[] ks = AesBlock(key, ctr);
                int n = Math.Min(16, data.Length - p);
                for (int i = 0; i < n; i++) outp[p + i] = (byte)(data[p + i] ^ ks[i]);
            }
            return outp;
        }

        public static byte[] Seal(byte[] key, byte[] nonce, byte[] aad, byte[] plain, out byte[] tag)
        {
            byte[] cipher = Ctr(key, nonce, plain);
            tag = Tag(key, nonce, aad, cipher);
            return cipher;
        }

        public static bool Open(byte[] key, byte[] nonce, byte[] aad, byte[] cipher, byte[] tag, out byte[] plain)
        {
            plain = null;
            byte[] want = Tag(key, nonce, aad, cipher);
            for (int i = 0; i < 16; i++) if (want[i] != tag[i]) return false;
            plain = Ctr(key, nonce, cipher);
            return true;
        }
    }
}
