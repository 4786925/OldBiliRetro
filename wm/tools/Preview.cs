using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace OldBiliRetro
{
    /// <summary>桌面预览器：用同一份绘制代码渲染 PNG，验证布局与真机一致。</summary>
    static class PreviewMain
    {
        [STAThread]
        static void Main(string[] args)
        {
            string outDir = args.Length > 0 ? args[0] : "out";
            Directory.CreateDirectory(outDir);

            Shot(outDir, 240, 320, 1, 0, "01_home_240x320.png");
            Shot(outDir, 240, 320, 1, 1, "02_detail_240x320.png");
            Shot(outDir, 240, 320, 1, 2, "03_settings_240x320.png");
            Shot(outDir, 480, 800, 2, 0, "04_home_480x800.png");
            Shot(outDir, 480, 800, 2, 1, "05_detail_480x800.png");
            ShotList(outDir, 480, 800, 2, "08_list_480.png", 37 * 2 * 3 + 20);
            ShotDetail(outDir, 480, 800, 2, "09_detail_480.png");
            ShotDownload(outDir, 480, 800, 2, "10_download_480.png");
            ShotSettings(outDir, 480, 800, 2, "11_settings_480.png");
            ShotConfirm(outDir, 480, 800, 2, "12_exit_480.png");
            ShotState(outDir, 480, 800, 2, "06_loading_480.png", true, null);
            ShotState(outDir, 480, 800, 2, "07_error_480.png", false, "接口返回 code=-352，列表为空");
            Console.WriteLine("done");
        }

        static void ShotConfirm(string dir, int w, int h, int k, string name)
        {
            UI.Init(k, w, h);
            using (Bitmap bmp = new Bitmap(w, h))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(UI.Face);
                    App app = new App();
                    app.Page = 0;
                    app.ConfirmExit = true;
                    app.Draw(g);
                }
                bmp.Save(Path.Combine(dir, name), ImageFormat.Png);
            }
            Console.WriteLine("saved " + name);
        }

        static void ShotSettings(string dir, int w, int h, int k, string name)
        {
            UI.Init(k, w, h);
            OldBiliRetro.Settings.Dir = @"\Storage Card\OldBiliRetro\data";
            OldBiliRetro.Settings.Load(OldBiliRetro.Settings.Dir);
            using (Bitmap bmp = new Bitmap(w, h))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(UI.Face);
                    App app = new App();
                    app.Page = 2;
                    app.SetCacheText = "占用 36 MB / 1 个视频";
                    app.Draw(g);
                }
                bmp.Save(Path.Combine(dir, name), ImageFormat.Png);
            }
            Console.WriteLine("saved " + name);
        }

        static void ShotDownload(string dir, int w, int h, int k, string name)
        {
            UI.Init(k, w, h);
            string[][] items = new string[3][];
            for (int i = 0; i < 3; i++) items[i] = new string[] { "视频标题 " + i, "UP:某某　1.2万　04:21", "BV1xx" };
            using (Bitmap bmp = new Bitmap(w, h))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(UI.Face);
                    App app = new App();
                    app.Page = 1;
                    app.ApplyDetail("【4K】城市夜景延时摄影 这是一个比较长的标题",
                                    "摄影师小明 · 12.3万播放 · 456弹幕",
                                    "简介文字", new string[][] { new string[] { "P1 正片", "04:21", "123" } }, null);
                    app.Downloading = true;
                    app.DlPct = 45;
                    app.DlGot = 33 * 1024 * 1024;
                    app.DlTotal = 75 * 1024 * 1024;
                    app.DlCaption = "正在下载视频 360P";
                    app.SpinPhase = 3;
                    app.Draw(g);
                }
                bmp.Save(Path.Combine(dir, name), ImageFormat.Png);
            }
            Console.WriteLine("saved " + name);
        }

        static void ShotDetail(string dir, int w, int h, int k, string name)
        {
            UI.Init(k, w, h);
            string[][] pages = new string[6][];
            for (int i = 0; i < pages.Length; i++)
                pages[i] = new string[] { "P" + (i + 1) + "  第 " + (i + 1) + " 集 标题比较长的情况", "0" + (2 + i) + ":" + (10 + i) };
            using (Bitmap bmp = new Bitmap(w, h))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(UI.Face);
                    App app = new App();
                    app.Page = 1;
                    app.ApplyDetail("【4K】城市夜景延时摄影 这是一个比较长的标题用来测试换行效果",
                                    "UP:摄影师小明　播放 12.3万　弹幕 456　04:21",
                                    "本家:BV1phN4zyE9b\n挑战视频里的恶搞片段就配上菜之后大家都在唱(\n\n第二段：这里验证空行和长句折行是否正常，应该不会叠在一起。",
                                    pages, null);
                    app.Draw(g);
                }
                bmp.Save(Path.Combine(dir, name), ImageFormat.Png);
            }
            Console.WriteLine("saved " + name);
        }

        static void ShotList(string dir, int w, int h, int k, string name, int scroll)
        {
            UI.Init(k, w, h);
            string[][] items = new string[20][];
            string[] titles = {
                "感激相遇，家人们有缘再见！", "今天吃腊肉糯米稀饭", "《 窝 很 胆 小 ！》",
                "【4K】城市夜景延时摄影", "手工耿：又做了个没用的东西", "三分钟看完一部电影",
                "老式诺基亚还能干什么", "农村赶集实录", "这个UP主太狠了",
                "猫咪的一天", "为什么天空是蓝色的", "纪录片：长城",
                "用C#写一个操作系统", "2006年的手机长什么样", "测评：十年前的MP4",
                "深夜食堂：一碗面", "拆解一台老电脑", "钢琴曲：雨的印记",
                "旅行vlog：去大理", "科普：黑洞是什么" };
            for (int i = 0; i < items.Length; i++)
                items[i] = new string[] { titles[i], "UP:某UP主　12.3万　04:21" };
            using (Bitmap bmp = new Bitmap(w, h))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(UI.Face);
                    App app = new App();
                    app.Page = 0;
                    app.SetItems(items);
                    app.CanLoadMore = true;
                    app.ScrollPx = scroll;
                    app.ClampScroll();
                    app.Draw(g);
                }
                bmp.Save(Path.Combine(dir, name), ImageFormat.Png);
            }
            Console.WriteLine("saved " + name);
        }

        static void ShotState(string dir, int w, int h, int k, string name, bool loading, string err)
        {
            UI.Init(k, w, h);
            using (Bitmap bmp = new Bitmap(w, h))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(UI.Face);
                    App app = new App();
                    app.Page = 0;
                    app.Loading = loading;
                    app.LoadError = err;
                    app.SpinPhase = 3;
                    app.Draw(g);
                }
                bmp.Save(Path.Combine(dir, name), ImageFormat.Png);
            }
            Console.WriteLine("saved " + name);
        }

        static void Shot(string dir, int w, int h, int k, int page, string name)
        {
            UI.Init(k, w, h);
            using (Bitmap bmp = new Bitmap(w, h))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(UI.Face);
                    App app = new App();
                    app.Page = page;
                    if (page == 0) { app.Sel = 0; app.Top = 0; }
                    app.Draw(g);
                }
                bmp.Save(Path.Combine(dir, name), ImageFormat.Png);
            }
            Console.WriteLine("saved " + name + " " + w + "x" + h);
        }
    }
}
