using System;
using System.Drawing;
using System.Windows.Forms;

namespace OldBiliRetro
{
    /// <summary>全部按 240x320 逻辑坐标写，k=1 直接画，k=2 全部乘 2。</summary>
    public static class UI
    {
        public static int K = 1;
        public static int W = 240, H = 320;

        public static Color Face = Color.FromArgb(236, 233, 216);
        public static Color FaceD = Color.FromArgb(212, 208, 200);
        public static Color Hi = Color.White;
        public static Color Sh = Color.FromArgb(128, 128, 128);
        public static Color SelBg = Color.FromArgb(49, 106, 197);
        public static Color SelSub = Color.FromArgb(220, 232, 252);
        public static Color FocusC = Color.Yellow;
        public static Color Txt = Color.Black;
        public static Color Dim = Color.FromArgb(102, 102, 102);
        public static Color ListBg = Color.White;
        public static Color LinkC = Color.FromArgb(20, 70, 140);
        public static Color T1 = Color.FromArgb(90, 155, 224);
        public static Color T2 = Color.FromArgb(46, 107, 192);
        public static Color T3 = Color.FromArgb(23, 74, 145);

        public static Font FTitle, FList, FSub, FSmall, FSmallB;

        static readonly SolidBrush B = new SolidBrush(Color.Black);
        static readonly Pen P = new Pen(Color.Black);
        static Graphics scratch;

        public static void Init(int k, int w, int h)
        {
            K = k; W = w; H = h;
            FTitle = Mk(12 * k, FontStyle.Bold);
            FList = Mk(12 * k, FontStyle.Regular);
            FSub = Mk(11 * k, FontStyle.Regular);
            FSmall = Mk(11 * k, FontStyle.Regular);
            FSmallB = Mk(11 * k, FontStyle.Bold);
        }

        static Graphics Scratch()
        {
            if (scratch == null)
            {
                Bitmap b = new Bitmap(4, 4);
                scratch = Graphics.FromImage(b);
            }
            return scratch;
        }

        /// <summary>
        /// 按“一个汉字 = px 像素宽”标定字号。CF 没有 GraphicsUnit.Pixel，
        /// 只认 point，而 point→px 的换算随设备 DPI 变，所以量一次再校正。
        /// </summary>
        static Font Mk(int px, FontStyle st)
        {
            float pt = px * 0.75f;
            Font f = null;
            for (int i = 0; i < 6; i++)
            {
                if (f != null) f.Dispose();
                f = new Font("宋体", pt, st);
                float em = Scratch().MeasureString("国国国国国", f).Width / 5f;
                if (Math.Abs(em - px) <= 0.6f) break;
                pt = pt * px / Math.Max(0.5f, em);
            }
            return f;
        }

        public static int S(int v) { return v * K; }

        // ---------- 基础绘制
        public static void Fill(Graphics g, Color c, int x, int y, int w, int h)
        {
            B.Color = c; g.FillRectangle(B, x, y, w, h);
        }

        public static void Line(Graphics g, Color c, int x1, int y1, int x2, int y2)
        {
            P.Color = c; P.Width = 1; g.DrawLine(P, x1, y1, x2, y2);
        }

        public static void Text(Graphics g, string s, Font f, Color c, int x, int y)
        {
            B.Color = c;
            g.DrawString(s, f, B, x, y);
        }

        /// <summary>一行文字实际需要的高度（DrawString 有内部行距，不能按字号硬算）。</summary>
        public static int LineH(Graphics g, Font f)
        {
            return (int)Math.Ceiling(g.MeasureString("测Ag", f).Height);
        }

        public static int TextW(Graphics g, string s, Font f)
        {
            return (int)Math.Ceiling(g.MeasureString(s, f).Width);
        }

        public static void TextC(Graphics g, string s, Font f, Color c, int cx, int y)
        {
            B.Color = c;
            g.DrawString(s, f, B, cx - TextW(g, s, f) / 2, y);
        }

        public static void TextR(Graphics g, string s, Font f, Color c, int rx, int y)
        {
            B.Color = c;
            g.DrawString(s, f, B, rx - TextW(g, s, f), y);
        }

        public static void Rect(Graphics g, Color c, int x, int y, int w, int h)
        {
            P.Color = c; P.Width = 1;
            g.DrawRectangle(P, x, y, w - 1, h - 1);
        }

        /// <summary>Win32 按钮：1px 深灰外框 + 内部上浅下深 + 左上白高光 / 右下灰阴影。</summary>
        public static void Raised(Graphics g, int x, int y, int w, int h)
        {
            Fill(g, Color.FromArgb(246, 245, 238), x + 1, y + 1, w - 2, h / 2 - 1);
            Fill(g, Color.FromArgb(226, 223, 210), x + 1, y + h / 2, w - 2, h - h / 2 - 1);
            Rect(g, Sh, x, y, w, h);
            Line(g, Hi, x + 1, y + 1, x + w - 2, y + 1);
            Line(g, Hi, x + 1, y + 1, x + 1, y + h - 2);
            Line(g, Color.FromArgb(163, 159, 151), x + 1, y + h - 2, x + w - 2, y + h - 2);
            Line(g, Color.FromArgb(163, 159, 151), x + w - 2, y + 1, x + w - 2, y + h - 2);
        }

        public static void Pressed(Graphics g, int x, int y, int w, int h)
        {
            Fill(g, Color.FromArgb(214, 210, 198), x + 1, y + 1, w - 2, h - 2);
            Rect(g, Sh, x, y, w, h);
            Line(g, Color.FromArgb(163, 159, 151), x + 1, y + 1, x + w - 2, y + 1);
            Line(g, Color.FromArgb(163, 159, 151), x + 1, y + 1, x + 1, y + h - 2);
            Line(g, Hi, x + 1, y + h - 2, x + w - 2, y + h - 2);
            Line(g, Hi, x + w - 2, y + 1, x + w - 2, y + h - 2);
        }

        public static void Sunken(Graphics g, int x, int y, int w, int h, Color fill)
        {
            Fill(g, fill, x + 1, y + 1, w - 2, h - 2);
            Rect(g, Sh, x, y, w, h);
            Line(g, Color.FromArgb(163, 159, 151), x + 1, y + 1, x + w - 2, y + 1);
            Line(g, Color.FromArgb(163, 159, 151), x + 1, y + 1, x + 1, y + h - 2);
            Line(g, Hi, x + 1, y + h - 2, x + w - 2, y + h - 2);
            Line(g, Hi, x + w - 2, y + 1, x + w - 2, y + h - 2);
        }

        static Bitmap dotCache;
        static int dotW, dotColor;

        /// <summary>虚线分隔：缓存整条位图，避免每行上百次 FillRectangle（低配设备上很关键）。</summary>
        public static void Dotted(Graphics g, int x, int y, int w, Color c)
        {
            int key = c.ToArgb();
            if (dotCache == null || dotW != w || dotColor != key)
            {
                dotCache = new Bitmap(w < 1 ? 1 : w, K);
                using (Graphics dg = Graphics.FromImage(dotCache))
                {
                    dg.Clear(Color.Transparent);
                    Brush db = new SolidBrush(c);
                    for (int i = 0; i < w; i += 2 * K) dg.FillRectangle(db, i, 0, K, K);
                    db.Dispose();
                }
                dotW = w;
                dotColor = key;
            }
            g.DrawImage(dotCache, x, y);
        }

        public static void FillTriangle(Graphics g, Color c, int x, int y, int w, int h)
        {
            B.Color = c;
            g.FillPolygon(B, new Point[] {
                new Point(x, y), new Point(x + w, y), new Point(x + w / 2, y + h) });
        }

        public static void FocusRect(Graphics g, int x, int y, int w, int h)
        {
            B.Color = FocusC;
            int step = 2 * K;
            for (int i = 0; i < w; i += step)
            {
                g.FillRectangle(B, x + i, y, K, K);
                g.FillRectangle(B, x + i, y + h - K, K, K);
            }
            for (int j = 0; j < h; j += step)
            {
                g.FillRectangle(B, x, y + j, K, K);
                g.FillRectangle(B, x + w - K, y + j, K, K);
            }
        }

        // ---------- 窗体
        public static int TitleBar(Graphics g, string title)
        {
            int th = S(26);
            for (int i = 0; i < th; i++)
            {
                double t = (double)i / Math.Max(1, th - 1);
                Color c;
                if (t < 0.5) c = Lerp(T1, T2, t / 0.5);
                else c = Lerp(T2, T3, (t - 0.5) / 0.5);
                Fill(g, c, 0, i, W, 1);
            }
            Line(g, Color.FromArgb(12, 40, 78), 0, th - 1, W - 1, th - 1);

            int q = S(16);
            g.DrawImage(Icons.Get(Icons.FLAG, K), S(3), S(5));

            TextC(g, title, FTitle, Color.White, W / 2, (th - S(12)) / 2 - S(1));

            int okw = S(20), okh = S(18);
            int okx = W - okw - S(4), oky = S(4);
            Raised(g, okx, oky, okw, okh);
            TextC(g, "X", FSmallB, Txt, okx + okw / 2, oky + (okh - S(11)) / 2);
            return th;
        }

        public static Color Lerp(Color a, Color b, double t)
        {
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }

        public static int Toolbar(Graphics g, int y, string[] labels, int[] icons, int active)
        {
            int tbh = S(22);
            Fill(g, Face, 0, y, W, tbh);
            Line(g, Sh, 0, y + tbh - 1, W - 1, y + tbh - 1);
            Line(g, Hi, 0, y + tbh - 2, W - 1, y + tbh - 2);

            int n = labels.Length;
            int bw = (W - S(2)) / n;
            for (int i = 0; i < n; i++)
            {
                int bx = S(1) + i * bw;
                bool act = (i == active);
                Raised(g, bx, y + S(1), bw - 1, tbh - S(4));
                if (act) Pressed(g, bx, y + S(1), bw - 1, tbh - S(4));
                Icons.Draw(g, icons[i], bx + S(3), y + S(3), K);
                Text(g, labels[i], FSmall, Txt, bx + S(21), y + S(5));
            }
            return y + tbh;
        }

        /// <summary>搜索条：标签 + 凹陷输入框 + 按钮。返回新 y。</summary>
        /// <summary>统一的加载指示器：6 个小圆点，亮的那颗随 phase 旋转。</summary>
        public static void Spinner(Graphics g, int cx, int cy, int phase, int radius)
        {
            const int Dots = 6;
            SolidBrush br = new SolidBrush(Color.Black);
            for (int i = 0; i < Dots; i++)
            {
                double ang = (i * 360.0 / Dots - 90) * Math.PI / 180.0;
                int px = cx + (int)(Math.Cos(ang) * radius);
                int py = cy + (int)(Math.Sin(ang) * radius);
                int lag = ((phase - i) % Dots + Dots) % Dots;
                br.Color = Mix(Dim, SelBg, 1.0 - lag / (double)Dots);
                int d = S(lag == 0 ? 7 : 5);
                g.FillEllipse(br, px - d / 2, py - d / 2, d, d);
            }
            br.Dispose();
        }

        /// <summary>居中的“加载中”块（圈 + 文字）。</summary>
        public static void LoadingBlock(Graphics g, int cx, int cy, int phase, string text)
        {
            Spinner(g, cx, cy, phase, S(16));
            TextC(g, text, FSmall, Dim, cx, cy + S(26));
        }

        public static int SearchBar(Graphics g, int y, string keyword, string hint, out int boxX, out int boxY, out int boxW, out int boxH)
        {
            int fh = S(23);
            Fill(g, Face, 0, y, W, fh);
            Line(g, Color.FromArgb(172, 168, 153), 0, y + fh - 1, W - 1, y + fh - 1);
            Text(g, "搜索:", FList, Txt, S(3), y + S(4));

            boxX = S(42); boxY = y + S(2); boxW = W - S(42) - S(46); boxH = S(19);
            Sunken(g, boxX, boxY, boxW, boxH, Color.White);
            string show = (keyword == null || keyword.Length == 0) ? hint : keyword;
            Region oldClip = g.Clip;
            g.Clip = new Region(new Rectangle(boxX + S(3), boxY, boxW - S(6), boxH));
            Text(g, show, FList, (keyword == null || keyword.Length == 0) ? Dim : Txt,
                 boxX + S(3), boxY + S(2));
            g.Clip = oldClip;

            int bx = boxX + boxW + S(3);
            Raised(g, bx, y + S(2), S(40), S(19));
            TextC(g, "搜索", FSub, Txt, bx + S(20), y + S(3));
            return y + fh;
        }

        public static int Filter(Graphics g, int y, string text)
        {
            int fh = S(22);
            Fill(g, Face, 0, y, W, fh);
            Line(g, Color.FromArgb(172, 168, 153), 0, y + fh - 1, W - 1, y + fh - 1);
            Text(g, "分区:", FList, Txt, S(3), y + S(4));
            int cw = W - S(42) - S(21);
            Sunken(g, S(42), y + S(2), cw, S(18), Color.White);
            Text(g, text, FList, Txt, S(46), y + S(4));
            int dbx = S(43) + cw;
            Raised(g, dbx, y + S(2), S(18), S(18));
            B.Color = Color.FromArgb(20, 20, 20);
            g.FillPolygon(B, new Point[] {
                new Point(dbx + S(5), y + S(9)), new Point(dbx + S(13), y + S(9)),
                new Point(dbx + S(9), y + S(14)) });
            return y + fh;
        }

        public static void SoftBar(Graphics g, string left, string right, string status)
        {
            int sk = S(26), sy = H - sk;
            for (int i = 0; i < sk; i++)
            {
                int v = 212 + (188 - 212) * i / Math.Max(1, sk - 1);
                Fill(g, Color.FromArgb(v, v, v - 6), 0, sy + i, W, 1);
            }
            Line(g, Hi, 0, sy, W - 1, sy);
            Line(g, Color.FromArgb(200, 196, 182), 0, sy + 1, W - 1, sy + 1);

            if (status != null)
            {
                Text(g, status, FList, Txt, S(6), sy + S(6));
                return;
            }
            Icons.Draw(g, Icons.MENU, S(3), sy + S(5), K);
            Text(g, left, FList, Txt, S(21), sy + S(5));
            TextR(g, right, FList, Txt, W - S(22), sy + S(5));
            Icons.Draw(g, Icons.CLOSE, W - S(20), sy + S(6), K);
            Line(g, Color.FromArgb(160, 156, 142), W / 2, sy + S(4), W / 2, sy + sk - S(4));
        }

        /// <summary>线性混合两个颜色（CF 没有 4 参 FromArgb，只能自己混）。</summary>
        public static Color Mix(Color a, Color b, double t)
        {
            if (t < 0) t = 0; if (t > 1) t = 1;
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }

        static Bitmap sbTrack;
        static int sbH;

        /// <summary>经典滚动条：上下按钮 + 可定位滑块。宽度比旧版加宽约 30%。</summary>
        public static void Scrollbar(Graphics g, int x, int y, int h, int thumbH, int thumbY)
        {
            int w = S(18);
            int b = S(15);
            Sunken(g, x, y, w, h, Color.FromArgb(245, 244, 234));

            // 点阵轨道缓存：原来每帧要画几千个点
            if (sbTrack == null || sbH != h)
            {
                sbTrack = new Bitmap(w - 2, h);
                using (Graphics tg = Graphics.FromImage(sbTrack))
                {
                    tg.Clear(Color.FromArgb(245, 244, 234));
                    Brush wb = new SolidBrush(Color.White);
                    for (int yy = 0; yy < h; yy += 4)
                        for (int xx = 0; xx < w - 2; xx += 4)
                            tg.FillRectangle(wb, xx, yy, 2, 2);
                    wb.Dispose();
                }
                sbH = h;
            }
            g.DrawImage(sbTrack, x + 1, y + 1);

            Raised(g, x + S(1), y + S(1), w - S(2), b - S(2));
            B.Color = Color.FromArgb(40, 40, 40);
            g.FillPolygon(B, new Point[] {
                new Point(x + S(5), y + S(9)), new Point(x + S(13), y + S(9)),
                new Point(x + S(9), y + S(5)) });

            int by = y + h - b + S(1);
            Raised(g, x + S(1), by, w - S(2), b - S(2));
            g.FillPolygon(B, new Point[] {
                new Point(x + S(5), by + S(5)), new Point(x + S(13), by + S(5)),
                new Point(x + S(9), by + S(9)) });

            if (thumbH < S(18)) thumbH = S(18);
            if (thumbY < y + b) thumbY = y + b;
            if (thumbY + thumbH > y + h - b) thumbY = y + h - b - thumbH;
            Raised(g, x + S(1), thumbY, w - S(2), thumbH);
            Fill(g, Color.FromArgb(205, 205, 200), x + S(2), thumbY + S(1), w - S(4), thumbH - S(2));
        }
    }
}
