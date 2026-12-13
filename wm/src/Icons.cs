using System;
using System.Drawing;
using System.IO;

namespace OldBiliRetro
{
    /// <summary>
    /// 16×16 像素贴图图标。
    /// 先用几何图元画在 16×16 画布上，然后做三件事让它变成"2006 年的图标"：
    ///   1. alpha 二值化 —— 干掉抗锯齿，边是硬的
    ///   2. 描边 —— 透明像素挨着实体就涂黑，1px 黑框
    ///   3. 斜面 —— 最上一行提亮、最下一行压暗
    /// 放大到 k 倍用逐像素填充，保证是"大像素"而不是插值糊掉。
    /// </summary>
    public static class Icons
    {
        public const int STAR = 0, CHART = 1, FOLDER = 2, MAG = 3, REFRESH = 4;
        public const int BACK = 5, PLAY = 6, DOWN = 7, MENU = 8, CLOSE = 9;
        public const int GEAR = 10, FLAG = 11, VIDEO = 12;
        public const int HOME = 13, PERSON = 14, BELL = 15;
        static readonly Color ORG = Color.FromArgb(230, 140, 30);

        static readonly Color K = Color.Black;
        static readonly Color YEL = Color.FromArgb(240, 200, 0);
        static readonly Color BLU = Color.FromArgb(0, 96, 190);
        static readonly Color LB = Color.FromArgb(120, 180, 240);
        static readonly Color GRN = Color.FromArgb(0, 150, 60);
        static readonly Color RED = Color.FromArgb(200, 30, 30);
        static readonly Color SIL = Color.FromArgb(200, 200, 200);
        static readonly Color WHT = Color.White;
        static readonly Color GRY = Color.FromArgb(120, 120, 120);

        static readonly Bitmap[] cache = new Bitmap[16];
        static readonly SolidBrush SB = new SolidBrush(Color.Black);

        delegate void Shape(Graphics g);

        /// <summary>可选：把真的老图标丢进 data\icons\&lt;名字&gt;.bmp（16x16），优先用它。</summary>
        public static string OverrideDir;

        static readonly string[] Names = {
            "star", "chart", "folder", "mag", "refresh", "back", "play",
            "down", "menu", "close", "gear", "flag", "video" };

        public static Bitmap Get(int id, int k)
        {
            if (cache[id] == null)
            {
                Bitmap ext = LoadOverride(id);
                cache[id] = ext != null ? ext : Build(id);
            }
            return k == 1 ? cache[id] : Scale(cache[id], k);
        }

        static Bitmap LoadOverride(int id)
        {
            if (OverrideDir == null) return null;
            try
            {
                string p = OverrideDir + "\\" + Names[id] + ".bmp";
                if (File.Exists(p)) return new Bitmap(p);
            }
            catch { }
            return null;
        }

        static Bitmap Build(int id)
        {
            switch (id)
            {
                case STAR: return Bake(Star);
                case CHART: return Bake(Chart);
                case FOLDER: return Bake(Folder);
                case MAG: return Bake(Mag);
                case REFRESH: return Bake(Refresh);
                case BACK: return Bake(Back);
                case PLAY: return Bake(Play);
                case DOWN: return Bake(Down);
                case MENU: return Bake(Menu);
                case CLOSE: return Bake(Close);
                case GEAR: return Bake(Gear);
                case FLAG: return Bake(Flag);
                case HOME: return Bake(Home);
                case PERSON: return Bake(Person);
                case BELL: return Bake(Bell);
                default: return Bake(Video);
            }
        }

        // ---------------- 形状（16×16 画布）
        static void Home(Graphics g)
        {
            SolidBrush b = new SolidBrush(BLU);
            // 屋顶
            g.FillPolygon(b, new Point[] {
                new Point(8, 1), new Point(15, 8), new Point(13, 8),
                new Point(13, 15), new Point(3, 15), new Point(3, 8), new Point(1, 8) });
            b.Dispose();
            // 门（挖白）
            SolidBrush w = new SolidBrush(Color.White);
            g.FillRectangle(w, 6, 10, 4, 5);
            w.Dispose();
        }

        static void Person(Graphics g)
        {
            SolidBrush b = new SolidBrush(ORG);
            g.FillEllipse(b, 5, 1, 7, 7);              // 头
            g.FillPolygon(b, new Point[] {             // 身体（半圆肩）
                new Point(2, 15), new Point(3, 10), new Point(5, 8),
                new Point(11, 8), new Point(13, 10), new Point(14, 15) });
            b.Dispose();
        }

        static void Bell(Graphics g)
        {
            SolidBrush b = new SolidBrush(RED);
            g.FillPolygon(b, new Point[] {
                new Point(3, 11), new Point(4, 10), new Point(4, 6),
                new Point(5, 3), new Point(8, 2), new Point(11, 3),
                new Point(12, 6), new Point(12, 10), new Point(13, 11) });
            g.FillRectangle(b, 6, 12, 4, 2);           // 铃舌
            g.FillRectangle(b, 7, 0, 2, 2);            // 提手
            b.Dispose();
        }


        static void Star(Graphics g)
        {
            Point[] p = new Point[10];
            for (int i = 0; i < 10; i++)
            {
                double a = -Math.PI / 2 + i * Math.PI / 5;
                int r = (i % 2 == 0) ? 7 : 3;
                p[i] = new Point(8 + (int)Math.Round(Math.Cos(a) * r),
                                 8 + (int)Math.Round(Math.Sin(a) * r));
            }
            SB.Color = YEL; g.FillPolygon(SB, p);
        }

        static void Chart(Graphics g)
        {
            SB.Color = BLU; g.FillRectangle(SB, 2, 9, 3, 5);
            SB.Color = RED; g.FillRectangle(SB, 6, 5, 3, 9);
            SB.Color = BLU; g.FillRectangle(SB, 10, 2, 3, 12);
        }

        static void Folder(Graphics g)
        {
            SB.Color = YEL;
            g.FillRectangle(SB, 2, 3, 6, 3);
            g.FillRectangle(SB, 2, 5, 12, 9);
        }

        static void Mag(Graphics g)
        {
            SB.Color = LB; g.FillEllipse(SB, 2, 2, 9, 9);
            SB.Color = WHT; g.FillEllipse(SB, 4, 4, 4, 4);
            Pen p = new Pen(SIL, 2);
            g.DrawLine(p, 10, 10, 14, 14);
        }

        static void Refresh(Graphics g)
        {
            // 8 段圆环，留两个缺口放箭头
            int[,] seg = { {7,1},{10,3},{12,6},{12,9},{10,12},{7,13},{4,12},{2,9} };
            SB.Color = GRN;
            for (int i = 0; i < 8; i++)
                g.FillRectangle(SB, seg[i, 0], seg[i, 1], 2, 2);
            // 箭头
            g.FillPolygon(SB, new Point[] { new Point(7, 0), new Point(11, 2), new Point(7, 4) });
            g.FillPolygon(SB, new Point[] { new Point(9, 15), new Point(5, 13), new Point(9, 11) });
        }

        static void Back(Graphics g)
        {
            SB.Color = BLU;
            g.FillPolygon(SB, new Point[] { new Point(3, 8), new Point(11, 2), new Point(11, 14) });
            g.FillRectangle(SB, 11, 2, 3, 12);
        }

        static void Play(Graphics g)
        {
            SB.Color = GRN;
            g.FillPolygon(SB, new Point[] { new Point(4, 2), new Point(4, 14), new Point(14, 8) });
        }

        static void Down(Graphics g)
        {
            SB.Color = BLU;
            g.FillRectangle(SB, 7, 1, 2, 8);
            g.FillPolygon(SB, new Point[] { new Point(3, 8), new Point(13, 8), new Point(8, 14) });
        }

        static void Menu(Graphics g)
        {
            SB.Color = WHT; g.FillRectangle(SB, 2, 2, 12, 12);
            SB.Color = GRY;
            for (int i = 0; i < 3; i++) g.FillRectangle(SB, 4, 5 + i * 3, 8, 1);
        }

        static void Close(Graphics g)
        {
            Pen p = new Pen(RED, 2);
            g.DrawLine(p, 4, 4, 12, 12);
            g.DrawLine(p, 12, 4, 4, 12);
        }

        static void Gear(Graphics g)
        {
            SB.Color = GRY;
            g.FillEllipse(SB, 4, 4, 8, 8);
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI / 4;
                g.FillRectangle(SB, 8 + (int)(Math.Cos(a) * 6) - 1,
                                    8 + (int)(Math.Sin(a) * 6) - 1, 2, 2);
            }
            SB.Color = SIL; g.FillEllipse(SB, 6, 6, 3, 3);
        }

        static void Flag(Graphics g)
        {
            SB.Color = Color.FromArgb(226, 60, 60); g.FillRectangle(SB, 1, 2, 6, 5);
            SB.Color = Color.FromArgb(80, 180, 80); g.FillRectangle(SB, 8, 2, 6, 5);
            SB.Color = Color.FromArgb(50, 110, 220); g.FillRectangle(SB, 1, 8, 6, 5);
            SB.Color = Color.FromArgb(250, 205, 50); g.FillRectangle(SB, 8, 8, 6, 5);
        }

        static void Video(Graphics g)
        {
            SB.Color = BLU; g.FillRectangle(SB, 2, 3, 12, 10);
            SB.Color = WHT;
            g.FillPolygon(SB, new Point[] { new Point(6, 5), new Point(6, 11), new Point(11, 8) });
        }

        // ---------------- 烘培：二值化 + 描边 + 斜面
        static Bitmap Bake(Shape s)
        {
            Bitmap tmp = new Bitmap(16, 16);
            using (Graphics g = Graphics.FromImage(tmp))
            {
                g.Clear(Color.Transparent);
                s(g);
            }
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    Color c = tmp.GetPixel(x, y);
                    tmp.SetPixel(x, y, c.A < 128 ? Color.Transparent
                                                 : Color.FromArgb(c.R, c.G, c.B));
                }
            Bitmap o = new Bitmap(16, 16);
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    Color c = tmp.GetPixel(x, y);
                    if (c.A == 0)
                    {
                        if (On(tmp, x - 1, y) || On(tmp, x + 1, y) || On(tmp, x, y - 1) || On(tmp, x, y + 1))
                            o.SetPixel(x, y, K);
                        else
                            o.SetPixel(x, y, Color.Transparent);
                    }
                    else if (!On(tmp, x, y - 1)) o.SetPixel(x, y, Tint(c, 1.45f));
                    else if (!On(tmp, x, y + 1)) o.SetPixel(x, y, Tint(c, 0.60f));
                    else o.SetPixel(x, y, c);
                }
            return o;
        }

        static bool On(Bitmap b, int x, int y)
        {
            if (x < 0 || y < 0 || x >= b.Width || y >= b.Height) return false;
            return b.GetPixel(x, y).A != 0;
        }

        static Color Tint(Color c, float f)
        {
            int r = (int)(c.R * f), gg = (int)(c.G * f), b = (int)(c.B * f);
            if (r > 255) r = 255; if (gg > 255) gg = 255; if (b > 255) b = 255;
            return Color.FromArgb(r, gg, b);
        }

        /// <summary>放大到 k 倍，逐像素填充（不插值，保持大像素感）。</summary>
        static Bitmap Scale(Bitmap src, int k)
        {
            Bitmap d = new Bitmap(src.Width * k, src.Height * k);
            using (Graphics g = Graphics.FromImage(d))
            {
                g.Clear(Color.Transparent);
                for (int y = 0; y < src.Height; y++)
                    for (int x = 0; x < src.Width; x++)
                    {
                        Color c = src.GetPixel(x, y);
                        if (c.A == 0) continue;
                        SB.Color = c;
                        g.FillRectangle(SB, x * k, y * k, k, k);
                    }
            }
            return d;
        }

        /// <summary>直接贴图（替代原来的矢量绘制）。</summary>
        public static void Draw(Graphics g, int id, int x, int y, int k)
        {
            g.DrawImage(Get(id, k), x, y);
        }
    }
}
