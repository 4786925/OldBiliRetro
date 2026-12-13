using System;

namespace OldBiliRetro
{
    /// <summary>
    /// 二维码编码器（按 ISO/IEC 18004 自己实现，未复制现成实现）。
    /// 支持：字节模式、纠错等级 M、版本 1..10。
    /// </summary>
    static class QrCode
    {
        static readonly int[] TotalCodewords = { 0, 26, 44, 70, 100, 134, 172, 196, 242, 292, 346 };
        static readonly int[] EcPerBlock = { 0, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26 };
        static readonly int[] BlockCount = { 0, 1, 1, 1, 2, 2, 4, 4, 4, 5, 6 };
        static readonly int[][] AlignPos =
        {
            new int[0], new int[0],
            new int[] { 6, 18 }, new int[] { 6, 22 }, new int[] { 6, 26 },
            new int[] { 6, 30 }, new int[] { 6, 34 }, new int[] { 6, 22, 38 },
            new int[] { 6, 24, 42 }, new int[] { 6, 26, 46 }, new int[] { 6, 28, 50 }
        };

        // ==================== 对外接口 ====================

        /// <summary>编码为模块矩阵（true = 黑）。自动挑选罚分最低的掩码。</summary>
        public static bool[][] Encode(string text)
        {
            byte[] data = System.Text.Encoding.UTF8.GetBytes(text ?? "");
            int ver = ChooseVersion(data.Length);
            byte[] final = BuildCodewords(ver, data);
            int size = ver * 4 + 17;

            bool[][] baseM = NewMatrix(size);
            bool[][] fn = NewMatrix(size);
            DrawFunctionPatterns(baseM, fn, ver, size);
            PlaceData(baseM, fn, size, final);

            bool[][] best = null;
            int bestScore = int.MaxValue;
            for (int mask = 0; mask < 8; mask++)
            {
                bool[][] t = Clone(baseM);
                ApplyMask(t, fn, mask);
                WriteFormat(t, size, mask);
                if (ver >= 7) WriteVersion(t, ver, size);
                int sc = Penalty(t, size);
                if (sc < bestScore) { bestScore = sc; best = t; }
            }
            return best;
        }

        /// <summary>测试用：输出数据码字 + 纠错码字（十六进制）。</summary>
        public static string DebugCodewords(string text)
        {
            byte[] data = System.Text.Encoding.UTF8.GetBytes(text ?? "");
            int ver = ChooseVersion(data.Length);
            byte[] f = BuildCodewords(ver, data);
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.Append("ver=").Append(ver).Append(" total=").Append(f.Length).Append(" : ");
            for (int i = 0; i < f.Length; i++) sb.Append(f[i].ToString("X2")).Append(' ');
            return sb.ToString();
        }

        /// <summary>测试用：按指定掩码生成。</summary>
        public static bool[][] EncodeWithMask(string text, int mask)
        {
            byte[] data = System.Text.Encoding.UTF8.GetBytes(text ?? "");
            int ver = ChooseVersion(data.Length);
            byte[] final = BuildCodewords(ver, data);
            int size = ver * 4 + 17;
            bool[][] m = NewMatrix(size);
            bool[][] fn = NewMatrix(size);
            DrawFunctionPatterns(m, fn, ver, size);
            PlaceData(m, fn, size, final);
            ApplyMask(m, fn, mask);
            WriteFormat(m, size, mask);
            if (ver >= 7) WriteVersion(m, ver, size);
            return m;
        }

        // ==================== 版本与码字 ====================

        static int DataCodewords(int ver)
        {
            return TotalCodewords[ver] - EcPerBlock[ver] * BlockCount[ver];
        }

        static int ChooseVersion(int dataLen)
        {
            for (int v = 1; v <= 10; v++)
            {
                int lenBits = v <= 9 ? 8 : 16;
                if (4 + lenBits + dataLen * 8 <= DataCodewords(v) * 8) return v;
            }
            throw new Exception("内容超出二维码版本 10 的容量");
        }

        static byte[] BuildCodewords(int ver, byte[] data)
        {
            int capBits = DataCodewords(ver) * 8;
            BitBuffer bb = new BitBuffer();
            bb.Append(4, 4);
            int lenBits = ver <= 9 ? 8 : 16;
            bb.Append(data.Length, lenBits);
            for (int i = 0; i < data.Length; i++) bb.Append(data[i], 8);

            int term = capBits - bb.Length;
            if (term > 4) term = 4;
            if (term > 0) bb.Append(0, term);
            while (bb.Length % 8 != 0) bb.Append(0, 1);

            byte[] dataCw = new byte[DataCodewords(ver)];
            for (int i = 0; i < dataCw.Length; i++) dataCw[i] = bb.ByteAt(i);

            int padStart = bb.Length / 8;
            bool alt = true;
            for (int i = padStart; i < dataCw.Length; i++) { dataCw[i] = (byte)(alt ? 0xEC : 0x11); alt = !alt; }

            int total = TotalCodewords[ver];
            int ecLen = EcPerBlock[ver];
            int blocks = BlockCount[ver];
            int totalData = total - ecLen * blocks;
            int shortLen = totalData / blocks;
            int numLong = totalData % blocks;

            byte[][] dBlocks = new byte[blocks][];
            byte[][] eBlocks = new byte[blocks][];
            int pos = 0;
            for (int b = 0; b < blocks; b++)
            {
                int len = shortLen + (b >= blocks - numLong ? 1 : 0);
                dBlocks[b] = new byte[len];
                Array.Copy(dataCw, pos, dBlocks[b], 0, len);
                pos += len;
                eBlocks[b] = ReedSolomon(dBlocks[b], ecLen);
            }

            byte[] final = new byte[total];
            int w = 0;
            int maxLen = shortLen + (numLong > 0 ? 1 : 0);
            for (int i = 0; i < maxLen; i++)
                for (int b = 0; b < blocks; b++)
                    if (i < dBlocks[b].Length) final[w++] = dBlocks[b][i];
            for (int i = 0; i < ecLen; i++)
                for (int b = 0; b < blocks; b++)
                    final[w++] = eBlocks[b][i];
            return final;
        }

        // ==================== GF(256) / Reed-Solomon ====================

        static readonly byte[] GfExp = new byte[512];
        static readonly byte[] GfLog = new byte[256];
        static bool gfReady;

        static void GfInit()
        {
            if (gfReady) return;
            int x = 1;
            for (int i = 0; i < 255; i++)
            {
                GfExp[i] = (byte)x;
                GfLog[x] = (byte)i;
                x <<= 1;
                if (x >= 256) x ^= 0x11D;
            }
            for (int i = 255; i < 512; i++) GfExp[i] = GfExp[i - 255];
            gfReady = true;
        }

        static byte GfMul(byte a, byte b)
        {
            if (a == 0 || b == 0) return 0;
            return GfExp[GfLog[a] + GfLog[b]];
        }

        static byte[] ReedSolomon(byte[] data, int ecLen)
        {
            GfInit();
            byte[] gen = new byte[ecLen];
            gen[ecLen - 1] = 1;
            byte root = 1;
            for (int i = 0; i < ecLen; i++)
            {
                for (int j = 0; j < ecLen; j++)
                {
                    gen[j] = GfMul(gen[j], root);
                    if (j + 1 < ecLen) gen[j] ^= gen[j + 1];
                }
                root = GfMul(root, 2);
            }

            byte[] rem = new byte[ecLen];
            for (int i = 0; i < data.Length; i++)
            {
                byte factor = (byte)(data[i] ^ rem[0]);
                for (int j = 0; j < ecLen - 1; j++) rem[j] = rem[j + 1];
                rem[ecLen - 1] = 0;
                for (int j = 0; j < ecLen; j++) rem[j] ^= GfMul(gen[j], factor);
            }
            return rem;
        }

        // ==================== 矩阵 ====================

        static bool[][] NewMatrix(int size)
        {
            bool[][] m = new bool[size][];
            for (int i = 0; i < size; i++) m[i] = new bool[size];
            return m;
        }

        static bool[][] Clone(bool[][] m)
        {
            bool[][] r = new bool[m.Length][];
            for (int i = 0; i < m.Length; i++) r[i] = (bool[])m[i].Clone();
            return r;
        }

        static void DrawFunctionPatterns(bool[][] m, bool[][] fn, int ver, int size)
        {
            Finder(m, fn, 0, 0);
            Finder(m, fn, size - 7, 0);
            Finder(m, fn, 0, size - 7);

            for (int i = 8; i < size - 8; i++)
            {
                m[6][i] = (i % 2 == 0); fn[6][i] = true;
                m[i][6] = (i % 2 == 0); fn[i][6] = true;
            }

            int[] ap = AlignPos[ver];
            for (int i = 0; i < ap.Length; i++)
                for (int j = 0; j < ap.Length; j++)
                {
                    int cx = ap[i], cy = ap[j];
                    if ((cx == 6 && cy == 6) || (cx == 6 && cy == size - 7) || (cx == size - 7 && cy == 6)) continue;
                    Align(m, fn, cx, cy);
                }

            m[size - 8][8] = true; fn[size - 8][8] = true;

            for (int i = 0; i < 9; i++)
            {
                if (i != 6) { fn[8][i] = true; fn[i][8] = true; }
            }
            fn[8][6] = true; fn[6][8] = true;
            for (int i = 0; i < 8; i++)
            {
                fn[8][size - 1 - i] = true;
                fn[size - 1 - i][8] = true;
            }

            if (ver >= 7)
            {
                for (int i = 0; i < 6; i++)
                    for (int j = 0; j < 3; j++)
                    {
                        fn[i][size - 11 + j] = true;
                        fn[size - 11 + j][i] = true;
                    }
            }
        }

        static void Finder(bool[][] m, bool[][] fn, int left, int top)
        {
            int size = m.Length;
            for (int y = -1; y <= 7; y++)
                for (int x = -1; x <= 7; x++)
                {
                    int py = top + y, px = left + x;
                    if (py < 0 || px < 0 || py >= size || px >= size) continue;
                    bool black =
                        (x >= 0 && x <= 6 && (y == 0 || y == 6)) ||
                        (y >= 0 && y <= 6 && (x == 0 || x == 6)) ||
                        (x >= 2 && x <= 4 && y >= 2 && y <= 4);
                    m[py][px] = black;
                    fn[py][px] = true;
                }
        }

        static void Align(bool[][] m, bool[][] fn, int cx, int cy)
        {
            for (int y = -2; y <= 2; y++)
                for (int x = -2; x <= 2; x++)
                {
                    bool black = Math.Abs(x) == 2 || Math.Abs(y) == 2 || (x == 0 && y == 0);
                    m[cy + y][cx + x] = black;
                    fn[cy + y][cx + x] = true;
                }
        }

        static void PlaceData(bool[][] m, bool[][] fn, int size, byte[] codewords)
        {
            int bitIdx = 0;
            int totalBits = codewords.Length * 8;
            for (int right = size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;
                bool upward = ((right + 1) & 2) == 0;
                for (int vert = 0; vert < size; vert++)
                {
                    int y = upward ? size - 1 - vert : vert;
                    for (int c = 0; c < 2; c++)
                    {
                        int x = right - c;
                        if (fn[y][x]) continue;
                        bool bit = false;
                        if (bitIdx < totalBits)
                        {
                            int by = bitIdx / 8, bi = 7 - (bitIdx % 8);
                            bit = ((codewords[by] >> bi) & 1) != 0;
                        }
                        m[y][x] = bit;
                        bitIdx++;
                    }
                }
            }
        }

        static void ApplyMask(bool[][] m, bool[][] fn, int mask)
        {
            int size = m.Length;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    if (fn[y][x]) continue;
                    bool inv;
                    switch (mask)
                    {
                        case 0: inv = ((y + x) % 2) == 0; break;
                        case 1: inv = (y % 2) == 0; break;
                        case 2: inv = (x % 3) == 0; break;
                        case 3: inv = ((y + x) % 3) == 0; break;
                        case 4: inv = (((y / 2) + (x / 3)) % 2) == 0; break;
                        case 5: inv = ((y * x) % 2 + (y * x) % 3) == 0; break;
                        case 6: inv = (((y * x) % 2 + (y * x) % 3) % 2) == 0; break;
                        default: inv = (((y + x) % 2 + (y * x) % 3) % 2) == 0; break;
                    }
                    if (inv) m[y][x] = !m[y][x];
                }
        }

        static void WriteFormat(bool[][] m, int size, int mask)
        {
            int data = (0x00 << 3) | mask;
            int rem = data;
            for (int i = 0; i < 10; i++) rem = (rem << 1) ^ (((rem >> 9) & 1) * 0x537);
            int bits = ((data << 10) | (rem & 0x3FF)) ^ 0x5412;

            // 注意：规范里的坐标是 (列, 行)，这里矩阵是 m[行][列]
            for (int i = 0; i < 15; i++)
            {
                bool bit = ((bits >> i) & 1) != 0;
                // 副本一：左上（竖排 + 横排）
                if (i < 6) m[i][8] = bit;
                else if (i == 6) m[7][8] = bit;
                else if (i == 7) m[8][8] = bit;
                else if (i == 8) m[8][7] = bit;
                else m[8][14 - i] = bit;

                // 副本二：左下竖排 + 右上横排
                if (i < 8) m[8][size - 1 - i] = bit;
                else m[size - 15 + i][8] = bit;
            }
            m[size - 8][8] = true;
        }

        static void WriteVersion(bool[][] m, int ver, int size)
        {
            int rem = ver;
            for (int i = 0; i < 12; i++) rem = (rem << 1) ^ (((rem >> 11) & 1) * 0x1F25);
            int bits = (ver << 12) | (rem & 0xFFF);
            for (int i = 0; i < 18; i++)
            {
                bool bit = ((bits >> i) & 1) != 0;
                int a = size - 11 + i % 3;
                int b = i / 3;
                m[b][a] = bit;
                m[a][b] = bit;
            }
        }

        static int Penalty(bool[][] m, int size)
        {
            int score = 0;
            for (int y = 0; y < size; y++)
            {
                int run = 1;
                for (int x = 1; x < size; x++)
                {
                    if (m[y][x] == m[y][x - 1]) run++;
                    else { if (run >= 5) score += 3 + (run - 5); run = 1; }
                }
                if (run >= 5) score += 3 + (run - 5);
            }
            for (int x = 0; x < size; x++)
            {
                int run = 1;
                for (int y = 1; y < size; y++)
                {
                    if (m[y][x] == m[y - 1][x]) run++;
                    else { if (run >= 5) score += 3 + (run - 5); run = 1; }
                }
                if (run >= 5) score += 3 + (run - 5);
            }
            for (int y = 0; y < size - 1; y++)
                for (int x = 0; x < size - 1; x++)
                {
                    bool c = m[y][x];
                    if (c == m[y][x + 1] && c == m[y + 1][x] && c == m[y + 1][x + 1]) score += 3;
                }
            for (int y = 0; y < size; y++)
                for (int x = 0; x + 10 < size; x++)
                {
                    if (m[y][x] && !m[y][x + 1] && m[y][x + 2] && m[y][x + 3] && m[y][x + 4]
                        && !m[y][x + 5] && m[y][x + 6] && !m[y][x + 7] && m[y][x + 8]
                        && !m[y][x + 9] && !m[y][x + 10]) score += 40;
                }
            for (int x = 0; x < size; x++)
                for (int y = 0; y + 10 < size; y++)
                {
                    if (m[y][x] && !m[y + 1][x] && m[y + 2][x] && m[y + 3][x] && m[y + 4][x]
                        && !m[y + 5][x] && m[y + 6][x] && !m[y + 7][x] && m[y + 8][x]
                        && !m[y + 9][x] && !m[y + 10][x]) score += 40;
                }
            int dark = 0;
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) if (m[y][x]) dark++;
            int pct = dark * 100 / (size * size);
            score += (Math.Abs(pct - 50) / 5) * 10;
            return score;
        }

        class BitBuffer
        {
            byte[] buf = new byte[1024];
            public int Length;

            public void Append(int value, int bits)
            {
                for (int i = bits - 1; i >= 0; i--)
                {
                    int idx = Length >> 3;
                    if (idx >= buf.Length) Array.Resize(ref buf, buf.Length * 2);
                    if (((value >> i) & 1) != 0) buf[idx] |= (byte)(0x80 >> (Length & 7));
                    Length++;
                }
            }

            public byte ByteAt(int i) { return buf[i]; }
        }
    }
}
