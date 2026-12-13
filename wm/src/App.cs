using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace OldBiliRetro
{
    public class App
    {
        public int Page;          // 0 首页 1 详情 2 设置
        public int Tab;           // 工具栏当前项
        public int HomeCat;       // 首页分类：0推荐 1热门 2番剧 3影视 4直播
        public static readonly string[] HomeCatNames = { "推荐", "热门", "番剧", "影视", "直播" };
        public int HomeCatY, HomeCatH;
        public int Sel;           // 列表选中行
        public int ScrollPx;      // 列表已滚动的像素（触屏滑动用）
        public bool CanLoadMore;  // 列表末尾是否显示"加载更多"
        public bool LoadingMore;

        // 详情页真实数据
        public string DTitle, DMeta, DDesc;
        public string[][] DPages;        // { 分P标题, 时长 }
        public bool DetailLoading;

        // 播放页
        public string PlayTitle;
        public long PlayPos, PlayDur;
        public bool PlayPaused;
        public int BtnPlayX, BtnPlayY, BtnPlayW, BtnPlayH;
        public int BtnSpeedX, BtnSpeedY, BtnSpeedW, BtnSpeedH;
        public int BtnBackX, BtnBackY, BtnBackW, BtnBackH;
        public int BarX, BarY, BarW, BarH;
        public double PlayRate = 1.0;
        public int VideoTop, VideoH;

        // 退出确认框
        public bool ConfirmExit;
        public bool AskLogout;
        public bool AskCopyDesc;
        public int CdYesX, CdYesY, CdYesW, CdYesH, CdNoX, CdNoY, CdNoW, CdNoH;
        public int LgYesX, LgYesY, LgYesW, LgYesH, LgNoX, LgNoY, LgNoW, LgNoH;
        public int ExitYesX, ExitYesY, ExitYesW, ExitYesH;
        public int ExitNoX, ExitNoY, ExitNoW, ExitNoH;

        // 下载进度（覆盖在任意页面之上）
        public bool Downloading;       // 对话框是否显示
        public bool DownloadActive;    // 任务是否在后台运行
        public int BtnBgX, BtnBgY, BtnBgW, BtnBgH;
        public int DlPct;
        public long DlGot, DlTotal;
        public string DlCaption;
        public int DlEtaSec = -1;          // 剩余秒数，-1 表示算不出来
        public int BtnCancelX, BtnCancelY, BtnCancelW, BtnCancelH;
        public string DetailError;
        public int Top;           // 列表首行
        public int SelP;          // 详情页分P选中
        public int PartY = -1;    // 详情页分P第一行的 y（绘制时写入，用于命中测试）
        public int PartH;
        public int LinkY = -1;    // “全部 12 个分P”的 y
        public string Status;
        public DateTime StatusUntil = DateTime.MinValue;

        public string[] TabNames = { "首页", "动态", "消息", "我的", "刷新" };
        public string[] DetailTabs = { "返回", "播放", "相关", "作者" };
        public int[] TabIcons = { Icons.HOME, Icons.CHART, Icons.BELL, Icons.PERSON, Icons.REFRESH };
        public int[] DetailIcons = { 5, 6, 0, 7 };
        public string FilterText = "全部推荐（综合）";
        public string Keyword = "";
        public int SearchBoxX, SearchBoxY, SearchBoxW, SearchBoxH;

        // 搜索页（page 5）
        public string[] History = new string[0];
        public IntBag HistRowY = new IntBag();
        public int HistDelX, HistDelY, HistDelW, HistDelH;
        public int HistCount;
        public int SearchType;                     // 0视频 1番剧 2影视 3直播 4用户
        public int SearchTabY, SearchTabH;
        public static readonly string[] SearchTypeNames = { "视频", "番剧", "影视", "直播", "用户" };
        public int HistRowH { get { return UI.S(26); } }
        public int HistFirstY = -1;

        public string[][] Items = new string[0][];
        public bool Loading;
        public string LoadError;
        public int SpinPhase;

        /// <summary>网络线程拿到真实列表后，由 UI 线程调这个灌进来。</summary>
        public void SetItems(string[][] items)
        {
            if (items == null || items.Length == 0) return;
            Items = items;
            Sel = 0;
            Top = 0;
            ScrollPx = 0;
            ClearRowCache();
            Loading = false;
            LoadError = null;
        }

        public string[] PartTitles = { "P1  那个乐队", "P2  明天也要打工", "P3  三人的放学后" };
        public string[] PartDurs = { "12:34", "12:31", "12:28" };

        public void Say(string s, double seconds)
        {
            Status = s;
            StatusUntil = DateTime.Now.AddSeconds(seconds);
        }

        public void Tick()
        {
            if (Status != null && DateTime.Now > StatusUntil) Status = null;
        }

        // ---------------- 几何
        public int ListTop { get { return Page == 0 ? UI.S(92) : (Page == 4 ? UI.S(49) : UI.S(70)); } }
        public int ListLeft { get { return 0; } }
        public int ListW { get { return UI.W - UI.S(18); } }
        public int RowH { get { return UI.S(37); } }
        public int ListH { get { return UI.H - UI.S(26) - ListTop; } }
        public int VisibleRows { get { return ListH / RowH; } }

        public int TotalRows { get { return Items.Length + (LoadingMore ? 1 : 0); } }

        public int MaxScroll
        {
            get { int m = TotalRows * RowH - ListH; return m < 0 ? 0 : m; }
        }

        public void ClampScroll()
        {
            if (ScrollPx < 0) ScrollPx = 0;
            if (ScrollPx > MaxScroll) ScrollPx = MaxScroll;
        }

        /// <summary>屏幕 y 落在第几行（含滚动偏移）；不在列表区返回 -1。</summary>
        public int RowAt(int y)
        {
            if (y < ListTop || y >= ListTop + ListH) return -1;
            int r = (y - ListTop + ScrollPx) / RowH;
            if (r < 0 || r >= TotalRows) return -1;
            return r;
        }

        /// <summary>滚动条滑块的位置和高度。</summary>
        public void ThumbRect(out int thumbH, out int thumbY)
        {
            int content = TotalRows * RowH;
            thumbH = content <= ListH ? ListH : ListH * ListH / content;
            if (thumbH < UI.S(24)) thumbH = UI.S(24);
            int track = ListH - thumbH;
            thumbY = ListTop + (MaxScroll == 0 ? 0 : track * ScrollPx / MaxScroll);
        }

        /// <summary>详情页命中测试：0..n 分P 序号；-9 “全部”链接；-2 没点中。</summary>
        public int HitPart(int y)
        {
            if (PartY < 0) return -2;
            int n = PartTitles.Length;
            if (y >= PartY && y < PartY + n * PartH) return (y - PartY) / PartH;
            if (LinkY >= 0 && y >= LinkY && y < LinkY + UI.S(16)) return -9;
            return -2;
        }

        /// <summary>键盘上下移动时，保证选中行在可视区里。</summary>
        public void InvalidateRows() { ClearRowCache(); }

        /// <summary>UI 线程调用：把网络线程抓到的详情灌进界面。</summary>
        public void ApplyDetail(string title, string meta, string desc, string[][] pages, string err)
        {
            DetailLoading = false;
            DetailError = err;
            DTitle = title;
            DMeta = meta;
            DDesc = desc;
            DPages = pages;
            SelP = 0;
        }

        /// <summary>进入详情页时先清空，显示加载态。</summary>
        public void BeginDetail()
        {
            DetailLoading = true;
            DetailError = null;
            DTitle = null;
            DMeta = null;
            DDesc = null;
            DPages = null;
            SelP = 0;
            Page = 1;
        }

        public void EnsureVisible()
        {
            int top = Sel * RowH;
            int bottom = top + RowH;
            if (top < ScrollPx) ScrollPx = top;
            if (bottom > ScrollPx + ListH) ScrollPx = bottom - ListH;
            ClampScroll();
        }

        /// <summary>追加一页数据，不打断当前滚动位置。</summary>
        public void AddItems(string[][] more)
        {
            LoadingMore = false;
            if (more == null || more.Length == 0) { CanLoadMore = false; return; }
            string[][] n = new string[Items.Length + more.Length][];
            Array.Copy(Items, n, Items.Length);
            Array.Copy(more, 0, n, Items.Length, more.Length);
            Items = n;
            ClearRowCache();
        }

        // ---------------- 绘制
        public void Draw(Graphics g)
        {
            UI.Fill(g, UI.Face, 0, 0, UI.W, UI.H);
            switch (Page)
            {
                case 0: DrawHome(g); break;
                case 1: DrawDetail(g); break;
                case 3: DrawPlayer(g); break;
                case 4: DrawSearch(g); break;
                case 5: DrawSearchPage(g); break;
                case 6: DrawMine(g); break;
                case 7: case 8: case 9: case 10: case 11: case 13: case 19: DrawExtra(g); break;
                case 12: DrawAbout(g); break;
                case 14: DrawLogin(g); break;
                case 15: DrawProfile(g); break;
                case 18: DrawCommentDetail(g); break;
                default: DrawSettings(g); break;
            }
            if (Downloading && DownloadActive) DrawDownload(g);
            if (ConfirmExit) DrawExitDialog(g);
            if (AskLogout) DrawLogoutDialog(g);
            if (AskCopyDesc) DrawCopyDescDialog(g);
            if (ReplyOpen) DrawReplyBar(g);
            if (FavPicker) DrawFavPicker(g);
            if (CoinPicker) DrawCoinPicker(g);
            string leftKey;
            if (Page == 5) leftKey = "清空(C)";
            else if (Page == 4) leftKey = "搜索(S)";
            else if (Page == 6) leftKey = "设置(S)";
            else if (Page >= 7) leftKey = "";
            else leftKey = "菜单(M)";
            UI.SoftBar(g, leftKey, Page == 0 ? "退出(X)" : "返回", Status);

            // 屏幕诊断（设置里可开，默认关）：底部红条 + 尺寸，用来适配不同机型
            if (Settings.DebugOverlay)
            {
                UI.Fill(g, Color.Red, 0, UI.H - UI.S(3), UI.W, UI.S(3));
                UI.Fill(g, Color.Red, UI.W - UI.S(3), 0, UI.S(3), UI.H);
                UI.Text(g, UI.W + "x" + UI.H + " k" + UI.K + " p" + Page, UI.FSub, Color.Red, UI.S(2), UI.H - UI.S(14));
            }
        }

        void DrawHome(Graphics g)
        {
            int y = UI.TitleBar(g, "老版哔哩");
            y = UI.Toolbar(g, y, TabNames, TabIcons, Tab);
            int bx, by, bw, bh;
            UI.SearchBar(g, y, "", "输入关键词搜索视频", out bx, out by, out bw, out bh);
            SearchBoxX = bx; SearchBoxY = by; SearchBoxW = bw; SearchBoxH = bh;

            // 分类行：推荐 / 热门 / 番剧 / 影视 / 直播
            HomeCatY = by + bh;
            HomeCatH = UI.S(22);
            UI.Fill(g, UI.Face, 0, HomeCatY, UI.W, HomeCatH);
            UI.Line(g, Color.FromArgb(170, 170, 170), 0, HomeCatY + HomeCatH - 1, UI.W - 1, HomeCatY + HomeCatH - 1);
            int cw = UI.W / HomeCatNames.Length;
            for (int i = 0; i < HomeCatNames.Length; i++)
            {
                bool sel = (HomeCat == i);
                if (sel) UI.Fill(g, Color.FromArgb(225, 225, 215), i * cw, HomeCatY, cw, HomeCatH);
                UI.TextC(g, HomeCatNames[i], sel ? UI.FSmallB : UI.FSub,
                         sel ? UI.Txt : UI.Dim, i * cw + cw / 2, HomeCatY + UI.S(3));
            }
            DrawList(g);
        }

        void DrawSearch(Graphics g)
        {
            string t = "搜索结果";
            if (SearchType >= 0 && SearchType < SearchTypeNames.Length)
                t += " · " + SearchTypeNames[SearchType];
            int y = UI.TitleBar(g, t);
            int bx, by, bw, bh;
            UI.SearchBar(g, y, Keyword, "输入关键词", out bx, out by, out bw, out bh);
            SearchBoxX = bx; SearchBoxY = by; SearchBoxW = bw; SearchBoxH = bh;
            DrawList(g);
        }

        /// <summary>独立搜索页：关键词输入 + 最近搜索（每条可删）。</summary>
        void DrawSearchPage(Graphics g)
        {
            int y = UI.TitleBar(g, "搜索");
            UI.Fill(g, UI.ListBg, 0, y, UI.W, UI.H - UI.S(26) - y);

            int bx, by, bw, bh;
            y = UI.SearchBar(g, y, Keyword, "输入关键词，回车搜索", out bx, out by, out bw, out bh);
            SearchBoxX = bx; SearchBoxY = by; SearchBoxW = bw; SearchBoxH = bh;

            // 类型页签（像当年的选项卡）
            SearchTabH = UI.S(22);
            SearchTabY = y;
            int tw = UI.W / SearchTypeNames.Length;
            for (int i = 0; i < SearchTypeNames.Length; i++)
            {
                bool on = (i == SearchType);
                int tx = i * tw;
                UI.Fill(g, on ? UI.ListBg : UI.Face, tx, y, tw, SearchTabH);
                if (on)
                {
                    // 选中：底部一条深色，和内容区连成一体
                    UI.Fill(g, UI.ListBg, tx, y, tw, SearchTabH);
                    UI.Fill(g, UI.SelBg, tx + UI.S(2), y + UI.S(4), tw - UI.S(4), UI.S(3));
                }
                UI.Line(g, Color.FromArgb(160, 160, 160), tx, y + SearchTabH - UI.K, tx + tw - 1, y + SearchTabH - UI.K);
                UI.TextC(g, SearchTypeNames[i], on ? UI.FSmallB : UI.FSmall,
                         on ? UI.Txt : UI.Dim, tx + tw / 2, y + UI.S(3));
            }
            y += SearchTabH;

            // 分组标题
            int gh = UI.S(19);
            UI.Fill(g, UI.FaceD, 0, y, UI.W, gh);
            UI.Fill(g, Color.FromArgb(150, 150, 150), 0, y + gh - UI.K, UI.W, UI.K);
            UI.Text(g, "最近搜索", UI.FSmallB, UI.Txt, UI.S(8), y + UI.S(3));
            y += gh;

            HistRowY.Reset();
            HistCount = History.Length;
            HistFirstY = y;

            if (History.Length == 0)
            {
                UI.Text(g, "（还没有搜索记录）", UI.FList, UI.Dim, UI.S(10), y + UI.S(6));
            }

            int rh = UI.S(26);
            for (int i = 0; i < History.Length; i++)
            {
                HistRowY[i] = y;
                // 悬停/无选中概念：统一白底
                UI.Fill(g, UI.ListBg, 0, y, UI.W, rh);
                UI.Dotted(g, UI.S(8), y + rh - UI.K, UI.W - UI.S(16), Color.FromArgb(200, 200, 200));
                Icons.Draw(g, Icons.MAG, UI.S(6), y + (rh - UI.S(16)) / 2, UI.K);
                UI.Text(g, History[i], UI.FList, UI.Txt, UI.S(28), y + UI.S(5));

                // 删除按钮
                int bw2 = UI.S(30), bh2 = UI.S(19);
                int bx2 = UI.W - bw2 - UI.S(8), by2 = y + (rh - bh2) / 2;
                UI.Raised(g, bx2, by2, bw2, bh2);
                UI.TextC(g, "×", UI.FSub, Color.FromArgb(160, 30, 30), bx2 + bw2 / 2, by2 + UI.S(2));
                HistDelX = bx2; HistDelY = by2; HistDelW = bw2; HistDelH = bh2;
                y += rh;
            }
        }

        // ---------------- 行缓存：文字排版一次，滚动时只搬位图
        Hashtable rowCache = new Hashtable();
        int rcW = -1, rcH = -1;

        void ClearRowCache()
        {
            foreach (DictionaryEntry e in rowCache) ((Bitmap)e.Value).Dispose();
            rowCache.Clear();
        }

        /// <summary>把一行画进位图并缓存；key 含选中状态。</summary>
        Bitmap RowBitmap(int idx, bool sel)
        {
            if (rcW != ListW || rcH != RowH) { ClearRowCache(); rcW = ListW; rcH = RowH; }
            int key = idx * 2 + (sel ? 1 : 0);
            Bitmap b = rowCache[key] as Bitmap;
            if (b != null) return b;

            if (rowCache.Count > 36) ClearRowCache();

            b = new Bitmap(rcW, rcH, System.Drawing.Imaging.PixelFormat.Format16bppRgb565);
            using (Graphics rg = Graphics.FromImage(b))
            {
                rg.Clear(sel ? UI.SelBg : UI.ListBg);
                DrawRow(rg, idx, sel, 0);
            }
            rowCache[key] = b;
            return b;
        }

        /// <summary>画一行内容（oy 是行的顶端纵坐标）。缓存模式和直接模式共用。</summary>
        void DrawRow(Graphics rg, int idx, bool sel, int oy)
        {
            Icons.Draw(rg, Icons.VIDEO, UI.S(4), oy + (RowH - UI.S(16)) / 2, UI.K);
            UI.Text(rg, Clip(rg, Items[idx][0], UI.FList, ListW - UI.S(36)), UI.FList,
                    sel ? Color.White : UI.Txt, UI.S(24), oy + UI.S(3));
            UI.Text(rg, Clip(rg, Items[idx][1], UI.FSub, ListW - UI.S(36)), UI.FSub,
                    sel ? UI.SelSub : UI.Dim, UI.S(24), oy + UI.S(19));
            if (!sel) UI.Dotted(rg, UI.S(24), oy + RowH - UI.K, ListW - UI.S(26),
                                Color.FromArgb(180, 180, 180));
        }

        /// <summary>丢掉不在可视范围内的缓存，控制内存（低配设备上很重要）。</summary>
        void TrimRowCache(int first, int last)
        {
            ArrayList dead = new ArrayList();
            foreach (DictionaryEntry e in rowCache)
            {
                int idx = (int)e.Key / 2;
                if (idx < first - 2 || idx > last + 2) dead.Add(e.Key);
            }
            for (int i = 0; i < dead.Count; i++)
            {
                Bitmap b = rowCache[dead[i]] as Bitmap;
                if (b != null) b.Dispose();
                rowCache.Remove(dead[i]);
            }
        }

        /// <summary>只画列表区 —— 滚动时不必重绘标题栏/工具栏。</summary>
        /// <summary>播放页：视频区由 DirectShow 子窗口渲染，这里只画控件。</summary>
        void DrawPlayer(Graphics g)
        {
            int th = UI.S(26);
            // 顶栏（自绘，不用系统标题栏样式，留最大视频区）
            UI.Fill(g, UI.Face, 0, 0, UI.W, th);
            UI.Fill(g, Color.FromArgb(128, 128, 128), 0, th - 1, UI.W, UI.K);
            UI.Text(g, Clip(g, PlayTitle ?? "播放", UI.FSmallB, UI.W - UI.S(40)), UI.FSmallB, UI.Txt, UI.S(4), UI.S(5));
            BtnBackW = UI.S(22); BtnBackH = UI.S(20);
            BtnBackX = UI.W - BtnBackW - UI.S(2); BtnBackY = UI.S(3);
            UI.Raised(g, BtnBackX, BtnBackY, BtnBackW, BtnBackH);
            UI.TextC(g, "×", UI.FSmallB, UI.Txt, BtnBackX + BtnBackW / 2, BtnBackY + UI.S(1));

            // 视频区（清成黑色，DirectShow 会盖在上面）
            VideoTop = th;
            int barH = UI.S(46);
            VideoH = UI.H - UI.S(26) - barH - th;
            UI.Fill(g, Color.Black, 0, VideoTop, UI.W, VideoH);

            // 控制条
            int by = VideoTop + VideoH;
            UI.Fill(g, UI.Face, 0, by, UI.W, barH);
            UI.Fill(g, Color.FromArgb(200, 200, 196), 0, by, UI.W, UI.K);

            int cy = by + UI.S(6);
            BtnPlayW = UI.S(46); BtnPlayH = UI.S(24);
            BtnPlayX = UI.S(4); BtnPlayY = cy;
            UI.Raised(g, BtnPlayX, BtnPlayY, BtnPlayW, BtnPlayH);
            UI.TextC(g, PlayPaused ? "▶ 播放" : "❚❚ 暂停", UI.FSub, UI.Txt,
                     BtnPlayX + BtnPlayW / 2, BtnPlayY + UI.S(3));

            BtnSpeedW = UI.S(46); BtnSpeedH = UI.S(24);
            BtnSpeedX = UI.W - BtnSpeedW - UI.S(4); BtnSpeedY = cy;
            UI.Raised(g, BtnSpeedX, BtnSpeedY, BtnSpeedW, BtnSpeedH);
            UI.TextC(g, PlayRate.ToString("0.0") + "x", UI.FSub, UI.Txt,
                     BtnSpeedX + BtnSpeedW / 2, BtnSpeedY + UI.S(3));

            // 进度条
            BarX = BtnPlayX + BtnPlayW + UI.S(6);
            BarW = BtnSpeedX - UI.S(6) - BarX;
            BarY = cy + UI.S(3);
            BarH = UI.S(10);
            UI.Sunken(g, BarX, BarY, BarW, BarH, Color.White);
            if (PlayDur > 0)
            {
                int fill = (int)((long)(BarW - UI.S(4)) * PlayPos / PlayDur);
                if (fill > 0) UI.Fill(g, UI.SelBg, BarX + UI.S(2), BarY + UI.S(2), fill, BarH - UI.S(4));
            }

            // 时间
            UI.TextC(g, FmtMs(PlayPos) + " / " + FmtMs(PlayDur), UI.FSmall, UI.Dim,
                     (BarX + BarW / 2), BarY + UI.S(12));
        }

        static string FmtEta(int sec)
        {
            if (sec < 60) return sec + " 秒";
            if (sec < 3600) return (sec / 60) + " 分 " + (sec % 60) + " 秒";
            return (sec / 3600) + " 小时 " + ((sec % 3600) / 60) + " 分";
        }

        static string FmtMs(long ms)
        {
            long s2 = ms / 1000;
            return (s2 / 60).ToString("00") + ":" + (s2 % 60).ToString("00");
        }

        /// <summary>退出二次确认：防误触。</summary>
        void DrawCoinPicker(Graphics g)
        {
            int w = UI.S(190), h = UI.S(96);
            int x = (UI.W - w) / 2, y = (UI.H - h) / 2;
            CoinX = x; CoinY = y; CoinW = w; CoinH = h;

            UI.Fill(g, Color.FromArgb(90, 90, 90), x + UI.S(2), y + UI.S(2), w, h);
            UI.Fill(g, UI.Face, x, y, w, h);
            UI.Fill(g, Color.FromArgb(40, 90, 160), x, y, w, UI.S(22));
            UI.TextC(g, "投币", UI.FSmallB, Color.White, x + w / 2, y + UI.S(4));
            string bal = CoinBalance < 0 ? "硬币余额：读取中…" : ("硬币余额：" + CoinBalance + " 枚");
            UI.TextC(g, bal, UI.FSub, CoinBalance == 0 ? Color.FromArgb(180, 40, 40) : UI.Dim,
                     x + w / 2, y + UI.S(26));
            if (CoinBalance == 0)
                UI.TextC(g, "没有硬币了，无法投币", UI.FSub, Color.FromArgb(180, 40, 40), x + w / 2, y + UI.S(40));

            Coin1W = UI.S(64); Coin1H = UI.S(28);
            Coin1X = x + UI.S(16); Coin1Y = y + UI.S(46);
            UI.Raised(g, Coin1X, Coin1Y, Coin1W, Coin1H);
            UI.TextC(g, "1 枚", UI.FList, UI.Txt, Coin1X + Coin1W / 2, Coin1Y + UI.S(4));

            Coin2W = Coin1W; Coin2H = Coin1H;
            Coin2X = x + w - Coin2W - UI.S(16); Coin2Y = Coin1Y;
            UI.Raised(g, Coin2X, Coin2Y, Coin2W, Coin2H);
            UI.TextC(g, "2 枚", UI.FList, UI.Txt, Coin2X + Coin2W / 2, Coin2Y + UI.S(4));

            CoinCW = UI.S(56); CoinCH = UI.S(20);
            CoinCX = x + (w - CoinCW) / 2; CoinCY = y + h - CoinCH - UI.S(5);
            UI.Raised(g, CoinCX, CoinCY, CoinCW, CoinCH);
            UI.TextC(g, "取消", UI.FSub, UI.Txt, CoinCX + CoinCW / 2, CoinCY + UI.S(1));
        }

        void DrawFavPicker(Graphics g)
        {
            int n = FavNames.Length;
            int rowH = UI.S(26);
            int w = UI.S(210);
            int h = UI.S(34) + n * rowH + UI.S(30);
            if (h > UI.H - UI.S(40)) h = UI.H - UI.S(40);
            int x = (UI.W - w) / 2, y = (UI.H - h) / 2;
            FavPanelX = x; FavPanelY = y; FavPanelW = w; FavPanelH = h;

            UI.Fill(g, Color.FromArgb(90, 90, 90), x + UI.S(2), y + UI.S(2), w, h);
            UI.Fill(g, UI.Face, x, y, w, h);
            UI.Fill(g, Color.FromArgb(40, 90, 160), x, y, w, UI.S(22));
            UI.TextC(g, FavCount > 0 ? ("选择收藏夹（已收藏 " + FavCount + " 个）") : "选择收藏夹",
                     UI.FSmallB, Color.White, x + w / 2, y + UI.S(4));

            FavListTop = y + UI.S(24);
            if (FavLoading)
            {
                FavListH = h - UI.S(24) - UI.S(30);
                FavMaxScroll = 0; FavScroll = 0;
                UI.LoadingBlock(g, x + w / 2, FavListTop + FavListH / 2 - UI.S(14), SpinPhase, "正在读取收藏夹…");
                FavCloseW = UI.S(70); FavCloseH = UI.S(22);
                FavCloseX = x + (w - FavCloseW) / 2; FavCloseY = y + h - FavCloseH - UI.S(5);
                UI.Raised(g, FavCloseX, FavCloseY, FavCloseW, FavCloseH);
                UI.TextC(g, "关闭", UI.FSub, UI.Txt, FavCloseX + FavCloseW / 2, FavCloseY + UI.S(2));
                return;
            }
            FavRowY.Clear();
            FavListH = h - UI.S(24) - UI.S(30);
            FavRowH2 = rowH;
            int contentH2 = n * rowH;
            FavMaxScroll = contentH2 > FavListH ? contentH2 - FavListH : 0;
            if (FavScroll > FavMaxScroll) FavScroll = FavMaxScroll;
            if (FavScroll < 0) FavScroll = 0;

            Region oldR = g.Clip;
            g.Clip = new Region(new Rectangle(x + UI.S(1), FavListTop, w - UI.S(2), FavListH));
            int cy = FavListTop - FavScroll;
            for (int i = 0; i < n; i++)
            {
                if (cy + rowH < FavListTop) { cy += rowH; continue; }
                if (cy > FavListTop + FavListH) break;
                FavRowY[i] = cy;
                if (i % 2 == 0) UI.Fill(g, Color.FromArgb(248, 248, 240), x + UI.S(1), cy, w - UI.S(2), rowH);
                // 勾选框
                Color markCol = FavChecked.Length > i && FavChecked[i] ? Color.FromArgb(30, 120, 40) : UI.Dim;
                UI.Text(g, FavChecked.Length > i && FavChecked[i] ? "[√]" : "[  ]", UI.FSub, markCol,
                        x + UI.S(6), cy + UI.S(5));
                UI.Text(g, FavNames[i], UI.FSub, UI.Txt, x + UI.S(30), cy + UI.S(5));
                cy += rowH;
            }
            g.Clip = new Region(new Rectangle(0, 0, UI.W, UI.H));

            // 滚动条
            if (FavMaxScroll > 0)
            {
                int th2 = FavListH * FavListH / (n * rowH);
                if (th2 < UI.S(16)) th2 = UI.S(16);
                int track2 = FavListH - th2;
                int ty2 = FavListTop + track2 * FavScroll / FavMaxScroll;
                UI.Scrollbar(g, x + w - UI.S(16), FavListTop, FavListH, th2, ty2);
            }

            FavCloseW = UI.S(70); FavCloseH = UI.S(22);
            FavCloseX = x + (w - FavCloseW) / 2; FavCloseY = y + h - FavCloseH - UI.S(5);
            UI.Raised(g, FavCloseX, FavCloseY, FavCloseW, FavCloseH);
            UI.TextC(g, "完成", UI.FSub, UI.Txt, FavCloseX + FavCloseW / 2, FavCloseY + UI.S(2));
        }

        void DrawReplyBar(Graphics g)
        {
            int barH = UI.S(30);
            ReplyY = UI.H / 2 - barH;
            ReplyH = barH;
            UI.Fill(g, UI.Face, 0, ReplyY, UI.W, barH);
            UI.Line(g, Color.FromArgb(120, 120, 120), 0, ReplyY, UI.W - 1, ReplyY);
            UI.Line(g, Color.FromArgb(120, 120, 120), 0, ReplyY + barH - 1, UI.W - 1, ReplyY + barH - 1);

            ReplyBtnW = UI.S(52); ReplyBtnH = UI.S(24);
            ReplyBtnX = UI.W - ReplyBtnW - UI.S(6);
            ReplyBtnY = ReplyY + (barH - ReplyBtnH) / 2;
            UI.Raised(g, ReplyBtnX, ReplyBtnY, ReplyBtnW, ReplyBtnH);
            UI.TextC(g, "发送", UI.FSub, UI.Txt, ReplyBtnX + ReplyBtnW / 2, ReplyBtnY + UI.S(3));
        }

        void DrawCopyDescDialog(Graphics g)
        {
            int w = UI.S(220), h = UI.S(92);
            int x = (UI.W - w) / 2, y = (UI.H - h) / 2;
            UI.Fill(g, Color.FromArgb(90, 90, 90), x + UI.S(2), y + UI.S(2), w, h);
            UI.Fill(g, UI.Face, x, y, w, h);
            UI.TextC(g, "复制简介", UI.FSmallB, UI.Txt, x + w / 2, y + UI.S(8));
            UI.TextC(g, "确定复制视频简介吗？", UI.FSub, UI.Txt, x + w / 2, y + UI.S(30));
            CdYesW = UI.S(70); CdYesH = UI.S(22);
            CdYesX = x + UI.S(18); CdYesY = y + h - CdYesH - UI.S(12);
            UI.Raised(g, CdYesX, CdYesY, CdYesW, CdYesH);
            UI.TextC(g, "是", UI.FSub, UI.Txt, CdYesX + CdYesW / 2, CdYesY + UI.S(3));
            CdNoW = CdYesW; CdNoH = CdYesH;
            CdNoX = x + w - CdNoW - UI.S(18); CdNoY = CdYesY;
            UI.Raised(g, CdNoX, CdNoY, CdNoW, CdNoH);
            UI.TextC(g, "否", UI.FSub, UI.Txt, CdNoX + CdNoW / 2, CdNoY + UI.S(3));
        }

        void DrawLogoutDialog(Graphics g)
        {
            int w = UI.S(210), h = UI.S(96);
            int x = (UI.W - w) / 2, y = (UI.H - h) / 2;
            UI.Fill(g, Color.FromArgb(90, 90, 90), x + UI.S(2), y + UI.S(2), w, h);
            UI.Fill(g, UI.Face, x, y, w, h);
            UI.TextC(g, "退出登录", UI.FSmallB, UI.Txt, x + w / 2, y + UI.S(8));
            UI.TextC(g, "您真的要退出登录吗？", UI.FSub, UI.Txt, x + w / 2, y + UI.S(30));

            LgYesW = UI.S(70); LgYesH = UI.S(22);
            LgYesX = x + UI.S(16); LgYesY = y + h - LgYesH - UI.S(12);
            UI.Raised(g, LgYesX, LgYesY, LgYesW, LgYesH);
            UI.TextC(g, "是", UI.FSub, UI.Txt, LgYesX + LgYesW / 2, LgYesY + UI.S(3));

            LgNoW = LgYesW; LgNoH = LgYesH;
            LgNoX = x + w - LgNoW - UI.S(16); LgNoY = LgYesY;
            UI.Raised(g, LgNoX, LgNoY, LgNoW, LgNoH);
            UI.TextC(g, "否", UI.FSub, UI.Txt, LgNoX + LgNoW / 2, LgNoY + UI.S(3));
        }

        void DrawExitDialog(Graphics g)
        {
            int w = UI.W - UI.S(60);
            int h = UI.S(104);
            int x = (UI.W - w) / 2;
            int y = (UI.H - h) / 2 - UI.S(20);

            UI.Fill(g, UI.Face, x, y, w, h);
            UI.Raised(g, x, y, w, h);

            UI.TextC(g, "确定要退出老版哔哩吗？", UI.FList, UI.Txt, UI.W / 2, y + UI.S(18));

            int bw = UI.S(76), bh = UI.S(24);
            ExitYesW = bw; ExitYesH = bh;
            ExitNoW = bw; ExitNoH = bh;
            ExitYesX = x + w / 2 - bw - UI.S(10);
            ExitYesY = y + h - bh - UI.S(12);
            ExitNoX = x + w / 2 + UI.S(10);
            ExitNoY = ExitYesY;

            UI.Raised(g, ExitYesX, ExitYesY, bw, bh);
            UI.TextC(g, "退出", UI.FList, UI.Txt, ExitYesX + bw / 2, ExitYesY + UI.S(4));
            UI.Raised(g, ExitNoX, ExitNoY, bw, bh);
            UI.TextC(g, "取消", UI.FList, UI.Txt, ExitNoX + bw / 2, ExitNoY + UI.S(4));
        }

        /// <summary>下载中的模态框：转圈 + 进度条 + 字节数。</summary>
        void DrawDownload(Graphics g)
        {
            int w = UI.W - UI.S(40);
            int h = UI.S(104);
            int x = (UI.W - w) / 2;
            int y = (UI.H - h) / 2 - UI.S(30);

            UI.Fill(g, UI.Face, x, y, w, h);
            UI.Raised(g, x, y, w, h);

            // 转圈
            int sxc = x + UI.S(18), syc = y + UI.S(30);
            for (int i = 0; i < 12; i++)
            {
                double ang = (i * 360.0 / 12 - 90) * Math.PI / 180.0;
                int px = sxc + (int)(Math.Cos(ang) * UI.S(9));
                int py = syc + (int)(Math.Sin(ang) * UI.S(9));
                int lag = ((SpinPhase - i) % 12 + 12) % 12;
                Color c = UI.Mix(UI.Dim, UI.SelBg, 1.0 - lag / 12.0);
                int sz = UI.S(lag == 0 ? 5 : 4);
                UI.Fill(g, c, px - sz / 2, py - sz / 2, sz, sz);
            }

            UI.Text(g, DlCaption ?? "正在下载", UI.FSmallB, UI.Txt, x + UI.S(36), y + UI.S(22));

            // 进度条
            int bx = x + UI.S(12), by = y + UI.S(46), bw = w - UI.S(24) - UI.S(40), bh = UI.S(18);
            UI.Sunken(g, bx, by, bw, bh, Color.White);
            int fill = (int)((long)(bw - UI.S(4)) * DlPct / 100);
            if (fill > 0)
            {
                UI.Fill(g, UI.SelBg, bx + UI.S(2), by + UI.S(2), fill, bh - UI.S(4));
                // 分段纹理，老式进度条的样子
                for (int i = UI.S(3); i < fill; i += UI.S(6))
                    UI.Fill(g, Color.FromArgb(90, 120, 190), bx + UI.S(2) + i, by + UI.S(2), UI.S(1), bh - UI.S(4));
            }

            UI.Text(g, DlPct + "%", UI.FSmallB, UI.Txt, bx + bw + UI.S(8), by);

            string sz1 = (DlGot / 1024 / 1024) + "." + ((DlGot / 1024) % 1024 * 10 / 1024) + "MB";
            string sz2 = DlTotal > 0
                ? (DlTotal / 1024 / 1024) + "." + ((DlTotal / 1024) % 1024 * 10 / 1024) + "MB"
                : "?";
            UI.TextC(g, sz1 + " / " + sz2, UI.FSmall, UI.Dim, x + w / 2, y + UI.S(70));

            // 剩余时间 + 取消按钮
            BtnCancelW = UI.S(64); BtnCancelH = UI.S(20);
            BtnCancelX = x + w - BtnCancelW - UI.S(8);
            BtnCancelY = y + h - BtnCancelH - UI.S(6);
            UI.Raised(g, BtnCancelX, BtnCancelY, BtnCancelW, BtnCancelH);
            UI.TextC(g, "取消", UI.FSub, UI.Txt, BtnCancelX + BtnCancelW / 2, BtnCancelY + UI.S(2));

            BtnBgW = UI.S(64); BtnBgH = UI.S(20);
            BtnBgX = BtnCancelX - BtnBgW - UI.S(6);
            BtnBgY = BtnCancelY;
            UI.Raised(g, BtnBgX, BtnBgY, BtnBgW, BtnBgH);
            UI.TextC(g, "后台", UI.FSub, UI.Txt, BtnBgX + BtnBgW / 2, BtnBgY + UI.S(2));

            if (DlEtaSec >= 0)
                UI.Text(g, "剩余 " + FmtEta(DlEtaSec), UI.FSmall, UI.Dim, x + UI.S(12), y + h - UI.S(22));
        }

        public void DrawList(Graphics g)
        {
            int listW = UI.W;          // 连滚动条一起覆盖，避免残影
            UI.Fill(g, UI.ListBg, 0, ListTop, listW, ListH);

            // 关键：裁剪到列表区，否则滚到边界时整行会画到筛选栏/软键栏上
            Region old = g.Clip;
            g.Clip = new Region(new Rectangle(0, ListTop, listW, ListH));

            if (Items.Length == 0)
            {
                DrawEmpty(g);
                g.Clip = new Region(new Rectangle(0, 0, UI.W, UI.H));
                return;
            }

            int first = ScrollPx / RowH;
            int off = ScrollPx % RowH;
            for (int i = 0; i <= VisibleRows + 1; i++)
            {
                int idx = first + i;
                if (idx >= TotalRows) break;
                int ry = ListTop + i * RowH - off;
                if (ry >= ListTop + ListH) break;
                if (ry + RowH <= ListTop) continue;

                if (idx >= Items.Length)
                {
                    // 末尾：正在加载下一页
                    UI.Fill(g, Color.FromArgb(240, 239, 228), 0, ry, ListW, RowH);
                    UI.TextC(g, "正在加载…", UI.FSmall, UI.Dim, ListW / 2, ry + (RowH - UI.S(14)) / 2);
                    continue;
                }

                // 整行搬位图：文字只排版一次
                if (Settings.LowMem)
                {
                    // 低内存模式：不建行位图，清底后直接画
                    bool sel2 = (idx == Sel);
                    UI.Fill(g, sel2 ? UI.SelBg : UI.ListBg, 0, ry, ListW, RowH);
                    DrawRow(g, idx, sel2, ry);
                }
                else g.DrawImage(RowBitmap(idx, idx == Sel), 0, ry);
            }
            TrimRowCache(first, first + VisibleRows + 1);

            // 选中行的焦点框（只有可见时才画）
            int selY = ListTop + (Sel - first) * RowH - off;
            if (Sel >= first && selY + RowH > ListTop && selY < ListTop + ListH)
                UI.FocusRect(g, UI.S(1), selY + UI.S(1), ListW - UI.S(2), RowH - UI.S(2));

            g.Clip = new Region(new Rectangle(0, 0, UI.W, UI.H));

            int thumbH2, thumbY2;
            ThumbRect(out thumbH2, out thumbY2);
            UI.Scrollbar(g, ListW, ListTop, ListH, thumbH2, thumbY2);
        }

        /// <summary>空列表：加载中转圈 / 失败提示 / 暂无内容。</summary>
        void DrawEmpty(Graphics g)
        {
            int cx = ListW / 2;
            int cy = ListTop + ListH / 2 - UI.S(20);
            if (Loading)
            {
                UI.LoadingBlock(g, cx, cy, SpinPhase, "正在加载…");
                return;
            }
            if (LoadError != null)
            {
                UI.TextC(g, Clip(g, LoadError, UI.FSmall, UI.W - UI.S(20)), UI.FSmall, UI.Dim, cx, cy);
                UI.TextC(g, "点屏幕重试", UI.FSub, UI.Dim, cx, cy + UI.S(24));
                return;
            }
            UI.TextC(g, "没有内容", UI.FSmall, UI.Dim, cx, cy);
        }

        void DrawDetail(Graphics g)
        {
            int y = UI.TitleBar(g, "视频详情");
            y = UI.Toolbar(g, y, DetailTabs, DetailIcons, -1);
            int lw = UI.W - UI.S(18);
            UI.Fill(g, UI.ListBg, 0, y, UI.W, UI.H - UI.S(26) - y);

            // 内容区裁剪（底部功能条上方）
            int contentTop = y;
            int contentBottom = UI.H - UI.S(26) - UI.S(24);
            Region oldClip = g.Clip;
            g.Clip = new Region(new Rectangle(0, contentTop, UI.W, contentBottom - contentTop));

            int cy = y + UI.S(6) - DetailScroll;

            if (DetailLoading)
            {
                int cx = UI.W / 2, my = y + (UI.H - y - UI.S(26)) / 2 - UI.S(10);
                UI.LoadingBlock(g, cx, my, SpinPhase, "正在加载视频信息…");
                return;
            }

            if (DetailError != null && DTitle == null)
            {
                UI.TextC(g, "加载失败", UI.FList, UI.Txt, UI.W / 2, cy + UI.S(40));
                UI.TextC(g, Clip(g, DetailError, UI.FSmall, UI.W - UI.S(20)),
                         UI.FSmall, UI.Dim, UI.W / 2, cy + UI.S(64));
                return;
            }

            string title = DTitle ?? ((Sel >= 0 && Sel < Items.Length) ? Items[Sel][0] : "视频详情");
            string meta = DMeta ?? ((Sel >= 0 && Sel < Items.Length) ? Items[Sel][1] : "");
            foreach (string ln in Wrap(g, title, UI.FList, lw - UI.S(8), 3))
            {
                UI.Text(g, ln, UI.FList, UI.Txt, UI.S(4), cy);
                cy += UI.S(17);
            }
            UI.Text(g, Clip(g, meta, UI.FSub, lw - UI.S(8)), UI.FSub, UI.Dim, UI.S(4), cy);
            cy += UI.S(16);
            if (PubDate != null && PubDate.Length > 0)
            {
                UI.Text(g, "发布于 " + PubDate, UI.FSub, UI.Dim, UI.S(4), cy);
                cy += UI.S(16);
            }
            UI.Dotted(g, UI.S(4), cy, lw - UI.S(8), Color.FromArgb(150, 150, 150));
            cy += UI.S(6);

            string[][] pages = DPages;
            int n = pages == null ? 0 : pages.Length;
            if (DetailSec != 1 && n > 0)
            {
                UI.Text(g, "分P（共 " + n + " 个）", UI.FSmallB, UI.Txt, UI.S(4), cy);
                cy += UI.S(16);
                PartY = cy;
                PartH = UI.S(24);
                for (int i2 = 0; i2 < n; i2++)
                {
                    bool sel = (i2 == SelP);
                    if (sel)
                    {
                        UI.Fill(g, UI.SelBg, 0, cy, lw, UI.S(24));
                        UI.Text(g, Clip(g, pages[i2][0], UI.FList, lw - UI.S(52)), UI.FList,
                                Color.White, UI.S(6), cy + UI.S(5));
                        UI.TextR(g, pages[i2][1], UI.FSub, UI.SelSub, lw - UI.S(6), cy + UI.S(6));
                        UI.FocusRect(g, UI.S(1), cy, lw - UI.S(2), UI.S(24));
                    }
                    else
                    {
                        UI.Text(g, Clip(g, pages[i2][0], UI.FList, lw - UI.S(52)), UI.FList,
                                UI.Txt, UI.S(6), cy + UI.S(5));
                        UI.TextR(g, pages[i2][1], UI.FSub, UI.Dim, lw - UI.S(6), cy + UI.S(6));
                        UI.Dotted(g, UI.S(6), cy + UI.S(23), lw - UI.S(12), Color.FromArgb(190, 190, 190));
                    }
                    cy += UI.S(24);
                }
                cy += UI.S(6);
                UI.Dotted(g, UI.S(4), cy, lw - UI.S(8), Color.FromArgb(150, 150, 150));
                cy += UI.S(6);
            }
            else PartY = -1;

            if (DetailSec != 2 && DDesc != null && DDesc.Length > 0)
            {
                UI.Text(g, "简介", UI.FSmallB, UI.Txt, UI.S(4), cy);
                cy += UI.S(15);
                int lh = UI.LineH(g, UI.FSmall);
                int used = 0;
                string[] paras = DDesc.Replace("\r", "").Split('\n');
                for (int pi = 0; pi < paras.Length && used < 12; pi++)
                {
                    string para = paras[pi].Trim();
                    if (para.Length == 0) { cy += lh / 2; continue; }   // 空行留一点缝
                    foreach (string ln in Wrap(g, para, UI.FSmall, lw - UI.S(8), 12 - used))
                    {
                        UI.Text(g, ln, UI.FSmall, Color.FromArgb(40, 40, 40), UI.S(4), cy);
                        cy += lh;
                        used++;
                        if (used >= 12) break;
                    }
                }
            }

            int contentH = (cy + DetailScroll) - y + UI.S(10);
            int viewH = contentBottom - contentTop;
            DetailMax = contentH > viewH ? contentH - viewH : 0;
            if (DetailScroll > DetailMax) DetailScroll = DetailMax;
            if (DetailScroll < 0) DetailScroll = 0;

            g.Clip = new Region(new Rectangle(0, 0, UI.W, UI.H));

            if (DetailMax > 0)
            {
                int thumbH = viewH * viewH / contentH;
                if (thumbH < UI.S(24)) thumbH = UI.S(24);
                int track = viewH - thumbH;
                int thumbY = contentTop + track * DetailScroll / DetailMax;
                UI.Scrollbar(g, lw, contentTop, viewH, thumbH, thumbY);
            }

            // 底部功能条：下载 / 分享 / 评论 / 相关 / 作者
            string[] labels = { DLiked ? "已赞" : "点赞", "投币", DFaved ? "已收藏" : "收藏", "分享", "评论" };
            ActH = UI.S(24);
            ActY = UI.H - UI.S(26) - ActH;
            ActW = UI.W / labels.Length;
            UI.Fill(g, UI.Face, 0, ActY, UI.W, ActH);
            UI.Line(g, Color.FromArgb(150, 150, 150), 0, ActY, UI.W - 1, ActY);
            for (int i2 = 0; i2 < labels.Length; i2++)
            {
                int bxx = i2 * ActW;
                ActHit[i2] = bxx;
                UI.Raised(g, bxx + UI.S(2), ActY + UI.S(2), ActW - UI.S(4), ActH - UI.S(4));
                UI.TextC(g, labels[i2], UI.FSub, UI.Txt, bxx + ActW / 2, ActY + UI.S(3));
            }
        }

        /// <summary>关于页（独立页面，不再挤在设置里）。</summary>
        void DrawAbout(Graphics g)
        {
            int y = UI.TitleBar(g, "关于");
            UI.Fill(g, UI.ListBg, 0, y, UI.W, UI.H - UI.S(26) - y);
            int cy = y + UI.S(10);

            Icons.Draw(g, Icons.FLAG, UI.S(8), cy, UI.K);
            UI.Text(g, "老版哔哩 for Windows Mobile", UI.FList, UI.Txt, UI.S(30), cy);
            cy += UI.S(22);
            UI.Text(g, "版本 " + typeof(App).Assembly.GetName().Version, UI.FSub, UI.Dim, UI.S(30), cy);
            cy += UI.S(24);

            UI.Dotted(g, UI.S(8), cy, UI.W - UI.S(16), Color.FromArgb(170, 170, 170));
            cy += UI.S(8);

            string[] lines = {
                "一个给老机器用的哔哩哔哩客户端。",
                "",
                "播放：边下边看，视频交给系统上",
                "已安装的 CorePlayer。",
                "",
                "网络：自研 TLS 1.2 + 证书自校验，",
                "不依赖设备证书库。",
                "",
                "登录票据保存在本机内存，用系统",
                "DPAPI 绑定设备加密，换机换卡都解不开。",
                "建议开启手机自带的锁屏密码。",
                "",
                "数据目录（便携，不写注册表）：",
                Settings.Dir ?? "?"
            };
            for (int i = 0; i < lines.Length; i++)
            {
                foreach (string ln in Wrap(g, lines[i], UI.FSmall, UI.W - UI.S(16), 3))
                {
                    UI.Text(g, ln, UI.FSmall, UI.Txt, UI.S(8), cy);
                    cy += UI.S(15);
                }
            }
        }

        // ---- 我的主页
        public string ProfName = "", ProfMid = "", ProfLevel = "";
        public int ProfTab;        // 0=视频 1=点赞 2=收藏
        public static readonly string[] ProfTabNames = { "视频", "点赞", "收藏" };
        public int ProfTabY, ProfTabH, ProfTabRowY;
        public IntBag ProfRowY = new IntBag();
        public int ProfCount;

        void DrawProfile(Graphics g)
        {
            int y = UI.TitleBar(g, "我的主页");
            UI.Fill(g, UI.ListBg, 0, y, UI.W, UI.H - UI.S(26) - y);
            int cy = y + UI.S(6);

            // 资料卡
            UI.Fill(g, Color.White, UI.S(4), cy, UI.W - UI.S(8), UI.S(52));
            UI.Sunken(g, UI.S(4), cy, UI.W - UI.S(8), UI.S(52), Color.White);
            Icons.Draw(g, Icons.FLAG, UI.S(10), cy + UI.S(10), UI.K);
            UI.Text(g, ProfName.Length > 0 ? ProfName : "（未获取到昵称）", UI.FList, UI.Txt, UI.S(34), cy + UI.S(6));
            UI.Text(g, "UID " + (ProfMid.Length > 0 ? ProfMid : "?") + "   " + ProfLevel, UI.FSub, UI.Dim, UI.S(34), cy + UI.S(28));
            cy += UI.S(60);

            // 视频 / 点赞 / 收藏 页签
            ProfTabY = cy;
            ProfTabH = UI.S(22);
            UI.Fill(g, UI.Face, 0, ProfTabY, UI.W, ProfTabH);
            int tw = UI.W / ProfTabNames.Length;
            for (int t = 0; t < ProfTabNames.Length; t++)
            {
                bool sel = (ProfTab == t);
                if (sel) UI.Fill(g, Color.FromArgb(225, 225, 215), t * tw, ProfTabY, tw, ProfTabH);
                UI.TextC(g, ProfTabNames[t], sel ? UI.FSmallB : UI.FSub, sel ? UI.Txt : UI.Dim,
                         t * tw + tw / 2, ProfTabY + UI.S(3));
            }
            UI.Line(g, Color.FromArgb(170, 170, 170), 0, ProfTabY + ProfTabH - 1, UI.W - 1, ProfTabY + ProfTabH - 1);
            ProfTabRowY = ProfTabY + ProfTabH;
            cy += ProfTabH + UI.S(4);

            string[] labels = { "我的收藏", "观看历史", "我的下载" };
            int[] icons = { Icons.STAR, Icons.MENU, Icons.DOWN };
            ProfCount = labels.Length;
            for (int i = 0; i < labels.Length; i++)
            {
                ProfRowY[i] = cy;
                UI.Fill(g, UI.ListBg, 0, cy, UI.W, UI.S(30));
                UI.Dotted(g, UI.S(28), cy + UI.S(30) - UI.K, UI.W - UI.S(36), Color.FromArgb(200, 200, 200));
                Icons.Draw(g, icons[i], UI.S(6), cy + UI.S(7), UI.K);
                UI.Text(g, labels[i], UI.FList, UI.Txt, UI.S(28), cy + UI.S(6));
                cy += UI.S(30);
            }
        }

        // ---- 登录页（二维码）
        public Bitmap QrBitmap;
        public string LoginStatus = "";
        public int LoginBtnX, LoginBtnY, LoginBtnW, LoginBtnH;

        void DrawLogin(Graphics g)
        {
            int y = UI.TitleBar(g, "登录");
            UI.Fill(g, UI.ListBg, 0, y, UI.W, UI.H - UI.S(26) - y);

            if (QrBitmap == null)
            {
                // 一颗大按钮 + 一行说明
                LoginBtnW = UI.W - UI.S(40);
                LoginBtnH = UI.S(40);
                LoginBtnX = UI.S(20);
                LoginBtnY = y + UI.S(60);
                UI.Raised(g, LoginBtnX, LoginBtnY, LoginBtnW, LoginBtnH);
                UI.TextC(g, "登  录", UI.FList, UI.Txt, LoginBtnX + LoginBtnW / 2, LoginBtnY + UI.S(10));

                string tip = LoginStatus.Length > 0 ? LoginStatus : "请点击按钮，生成二维码并登录";
                UI.TextC(g, tip, UI.FSmall, UI.Dim, UI.W / 2, LoginBtnY + LoginBtnH + UI.S(16));
                return;
            }

            // 已经有二维码
            int qx = (UI.W - QrBitmap.Width) / 2;
            int qy = y + UI.S(12);
            UI.Fill(g, Color.White, qx - UI.S(2), qy - UI.S(2), QrBitmap.Width + UI.S(4), QrBitmap.Height + UI.S(4));
            g.DrawImage(QrBitmap, qx, qy);
            string tip2 = LoginStatus.Length > 0 ? LoginStatus : "请用哔哩哔哩手机客户端扫描二维码";
            foreach (string ln in Wrap(g, tip2, UI.FSmall, UI.W - UI.S(24), 3))
            {
                UI.TextC(g, ln, UI.FSmall, UI.Txt, UI.W / 2, qy + QrBitmap.Height + UI.S(10));
            }
            UI.TextC(g, "点击二维码可重新生成", UI.FSub, UI.Dim, UI.W / 2, qy + QrBitmap.Height + UI.S(62));
        }

        // ---- 通用附加列表页（page>=6）：标题 + 行列表 + 每行右侧可选删除
        public string ExtraTitle = "";
        public string[] ExtraRows = new string[0];
        public string[] ExtraSubs = new string[0];
        public IntBag ExtraRowY = new IntBag();
        public int ExtraRowH { get { return RowH; } }
        public int ExtraCount;
        public bool ExtraDeletable;
        public int ExtraScroll;          // 附加页滚动像素
        public int ExMaxScroll;          // 附加页最大滚动
        public int ExtraListTop, ExtraListH;
        // ---- 评论（专用渲染）
        public ArrayList Comments = new ArrayList();
        public int CmtRowH { get { return UI.S(78); } }
        public int CmtSel = -1;
        public int CommentTotal;
        public CommentItem RootComment;              // 当前弹菜单的评论下标
        public bool CmtMenu;
        public IntBag CmtMenuX = new IntBag();
        public IntBag CmtMenuY = new IntBag();
        public int CmtMenuW, CmtMenuH;
        public string[] CmtMenuItems = new string[0];
        public CommentItem CommentDetail;      // 详细评论页用
        public string CmtDetailTitle = "评论详情";

        public bool ExtraLoading;           // 附加页正在加载
        public bool ExtraShowSort;          // 评论页显示排序按钮
        public string ExtraSortText = "热度";
        public int SortBtnX, SortBtnY, SortBtnW, SortBtnH;
        public int WriteBtnX, WriteBtnY, WriteBtnW, WriteBtnH;

        // ---- 回复输入条（输入框是原生 TextBox，按钮画在它右边）
        public bool ReplyOpen;
        public int ReplyY, ReplyH;
        public int ReplyBtnX, ReplyBtnY, ReplyBtnW, ReplyBtnH;

        void DrawExtra(Graphics g)
        {
            int y = UI.TitleBar(g, ExtraTitle);
            UI.Fill(g, UI.ListBg, 0, y, UI.W, UI.H - UI.S(26) - y);

            if (ExtraShowSort)
            {
                int bh = UI.S(22);
                UI.Fill(g, UI.Face, 0, y, UI.W, bh);
                UI.Line(g, Color.FromArgb(170, 170, 170), 0, y + bh - 1, UI.W - 1, y + bh - 1);
                UI.Text(g, CommentTotal > 0 ? ("评论 " + CommentTotal + "条") : "评论",
                        UI.FSmallB, UI.Txt, UI.S(6), y + UI.S(4));
                SortBtnW = UI.S(96); SortBtnH = UI.S(18);
                SortBtnX = UI.W - SortBtnW - UI.S(6); SortBtnY = y + UI.S(2);
                UI.Raised(g, SortBtnX, SortBtnY, SortBtnW, SortBtnH);
                UI.TextC(g, "排序：" + ExtraSortText, UI.FSub, UI.Txt,
                         SortBtnX + SortBtnW / 2, SortBtnY + UI.S(2));
                WriteBtnW = UI.S(56); WriteBtnH = UI.S(18);
                WriteBtnX = SortBtnX - WriteBtnW - UI.S(4); WriteBtnY = SortBtnY;
                UI.Raised(g, WriteBtnX, WriteBtnY, WriteBtnW, WriteBtnH);
                UI.TextC(g, "写评论", UI.FSub, UI.Txt, WriteBtnX + WriteBtnW / 2, WriteBtnY + UI.S(2));
                y += bh;
            }

            ExtraListTop = y;
            ExtraListH = UI.H - UI.S(26) - y;

            if (Page == 7) { DrawComments(g); return; }

            // 观看历史页顶部：两个并排按钮（默认在线）
            if (Page == 10)
            {
                int bh2 = UI.S(24);
                UI.Fill(g, UI.Face, 0, y, UI.W, bh2);
                UI.Line(g, Color.FromArgb(170, 170, 170), 0, y + bh2 - 1, UI.W - 1, y + bh2 - 1);
                HistTabW = (UI.W - UI.S(12)) / 2;
                HistTabH = UI.S(19);
                HistTabY = y + UI.S(2);
                HistTabX = UI.S(4);
                HistTab2X = HistTabX + HistTabW;
                bool on = HistOnline;
                if (!on) UI.Sunken(g, HistTabX, HistTabY, HistTabW, HistTabH, Color.FromArgb(225, 225, 215));
                else UI.Raised(g, HistTabX, HistTabY, HistTabW, HistTabH);
                UI.TextC(g, "本地历史", UI.FSub, on ? UI.Dim : UI.Txt, HistTabX + HistTabW / 2, HistTabY + UI.S(2));
                if (on) UI.Sunken(g, HistTab2X, HistTabY, HistTabW, HistTabH, Color.FromArgb(225, 225, 215));
                else UI.Raised(g, HistTab2X, HistTabY, HistTabW, HistTabH);
                UI.TextC(g, "在线历史", UI.FSub, on ? UI.Txt : UI.Dim, HistTab2X + HistTabW / 2, HistTabY + UI.S(2));
                y += bh2;
                ExtraListTop = y;
                ExtraListH = UI.H - UI.S(26) - y;
            }
            ExtraCount = ExtraRows.Length;
            int footer = ExtraLoading ? UI.S(28) : 0;
            int contentH = ExtraRows.Length * ExtraRowH + footer;
            ExMaxScroll = contentH > ExtraListH ? contentH - ExtraListH : 0;
            if (ExtraScroll > ExMaxScroll) ExtraScroll = ExMaxScroll;
            if (ExtraScroll < 0) ExtraScroll = 0;

            Region oldClip = g.Clip;
            g.Clip = new Region(new Rectangle(0, ExtraListTop, UI.W, ExtraListH));

            if (ExtraRows.Length == 0)
            {
                if (ExtraLoading)
                    UI.LoadingBlock(g, UI.W / 2, ExtraListTop + ExtraListH / 2 - UI.S(14), SpinPhase, "正在加载…");
                else
                    UI.TextC(g, "（空）", UI.FList, UI.Dim, UI.W / 2, ExtraListTop + UI.S(20));
                g.Clip = new Region(new Rectangle(0, 0, UI.W, UI.H));
                return;
            }

            for (int i = 0; i < ExtraRows.Length; i++)
            {
                int cy = ExtraListTop + i * ExtraRowH - ExtraScroll;
                if (cy + ExtraRowH < ExtraListTop) continue;
                if (cy > ExtraListTop + ExtraListH) break;

                UI.Fill(g, UI.ListBg, 0, cy, UI.W, ExtraRowH);
                Icons.Draw(g, Icons.VIDEO, UI.S(4), cy + (RowH - UI.S(16)) / 2, UI.K);
                int textW = ListW - UI.S(36) - (ExtraDeletable ? UI.S(24) : 0);
                if (Page == 7)
                {
                    int ly = cy + UI.S(3);
                    foreach (string ln in Wrap(g, ExtraRows[i], UI.FSub, textW, 2))
                    {
                        UI.Text(g, ln, UI.FSub, UI.Txt, UI.S(24), ly);
                        ly += UI.S(15);
                    }
                    if (ExtraSubs.Length > i && ExtraSubs[i] != null && ExtraSubs[i].Length > 0)
                        UI.Text(g, ExtraSubs[i], UI.FSub, UI.Dim, UI.S(24), cy + UI.S(36));
                }
                else
                {
                    UI.Text(g, Clip(g, ExtraRows[i], UI.FList, textW), UI.FList, UI.Txt, UI.S(24), cy + UI.S(3));
                    if (ExtraSubs.Length > i && ExtraSubs[i] != null && ExtraSubs[i].Length > 0)
                        UI.Text(g, Clip(g, ExtraSubs[i], UI.FSub, textW), UI.FSub, UI.Dim, UI.S(24), cy + UI.S(19));
                }
                if (ExtraDeletable)
                {
                    int bw = UI.S(26), bh = UI.S(18);
                    int bx = UI.W - bw - UI.S(6), by = cy + (ExtraRowH - bh) / 2;
                    UI.Raised(g, bx, by, bw, bh);
                    UI.TextC(g, "×", UI.FSub, Color.FromArgb(160, 30, 30), bx + bw / 2, by + UI.S(1));
                }
                UI.Dotted(g, UI.S(24), cy + RowH - UI.K, ListW - UI.S(26), Color.FromArgb(180, 180, 180));
            }
            if (ExtraLoading)
            {
                int fy = ExtraListTop + ExtraRows.Length * ExtraRowH - ExtraScroll;
                if (fy < ExtraListTop + ExtraListH)
                {
                    UI.Fill(g, UI.ListBg, 0, fy, UI.W, UI.S(28));
                    UI.Spinner(g, UI.W / 2 - UI.S(30), fy + UI.S(12), SpinPhase, UI.S(8));
                    UI.Text(g, "加载中…", UI.FSub, UI.Dim, UI.W / 2 - UI.S(18), fy + UI.S(4));
                }
            }
            g.Clip = new Region(new Rectangle(0, 0, UI.W, UI.H));

            if (ExMaxScroll > 0)
            {
                int thumbH = ExtraListH * ExtraListH / contentH;
                if (thumbH < UI.S(24)) thumbH = UI.S(24);
                int track = ExtraListH - thumbH;
                int thumbY = ExtraListTop + track * ExtraScroll / ExMaxScroll;
                UI.Scrollbar(g, ListW, ExtraListTop, ExtraListH, thumbH, thumbY);
            }
        }

        /// <summary>评论列表：昵称 + 等级 + UP 标记 / 正文两行 / 时间·IP·楼中楼。</summary>
        /// <summary>量一段文字宽度。</summary>
        int TW(Graphics g, string s, Font f)
        {
            if (s == null || s.Length == 0) return 0;
            try { return (int)g.MeasureString(s, f).Width; }
            catch { return s.Length * UI.S(8); }
        }

        /// <summary>评论列表：昵称+等级+UP / 正文两行 / 时间·IP·楼中楼 + 赞数。</summary>
        void DrawComments(Graphics g)
        {
            int textW = ListW - UI.S(12);
            int contentH = Comments.Count * CmtRowH;
            ExMaxScroll = contentH > ExtraListH ? contentH - ExtraListH : 0;
            if (ExtraScroll > ExMaxScroll) ExtraScroll = ExMaxScroll;
            if (ExtraScroll < 0) ExtraScroll = 0;
            ExtraCount = Comments.Count;

            // 楼中楼：顶部先画"源评论"，用浅色方框圈出来
            int top = ExtraListTop;
            if (RootComment != null)
            {
                int bh = UI.S(74);
                UI.Fill(g, Color.FromArgb(246, 245, 233), 0, top, UI.W, bh);
                UI.Sunken(g, 0, top, UI.W - UI.S(2), bh, Color.FromArgb(246, 245, 233));
                CommentItem rc = RootComment;
                int rx = UI.S(8);
                UI.Text(g, rc.Uname ?? "?", UI.FSub, UI.Txt, rx, top + UI.S(6));
                rx += TW(g, rc.Uname, UI.FSub) + UI.S(8);
                if (rc.Level > 0)
                {
                    string lv = "LV" + rc.Level;
                    UI.Text(g, lv, UI.FSub, Color.FromArgb(30, 90, 200), rx, top + UI.S(6));
                    rx += TW(g, lv, UI.FSub) + UI.S(8);
                }
                if (rc.IsUp)
                {
                    UI.Fill(g, Color.FromArgb(230, 60, 60), rx, top + UI.S(7), UI.S(20), UI.S(13));
                    UI.TextC(g, "UP", UI.FSub, Color.White, rx + UI.S(10), top + UI.S(5));
                }
                int ly2 = top + UI.S(24);
                int shown2 = 0;
                foreach (string ln in Wrap(g, rc.Message ?? "", UI.FSub, UI.W - UI.S(16), 2))
                {
                    UI.Text(g, ln, UI.FSub, UI.Txt, UI.S(8), ly2);
                    ly2 += UI.S(16);
                    if (++shown2 >= 2) break;
                }
                UI.Text(g, Clip(g, CommentFmt.Meta(rc), UI.FSub, UI.W - UI.S(90)), UI.FSub, UI.Dim, UI.S(8), top + bh - UI.S(20));
                UI.TextR(g, "赞 " + rc.Like, UI.FSub, UI.Dim, ListW - UI.S(4), top + bh - UI.S(20));
                top += bh + UI.S(2);
            }
            int listTop2 = top;
            int listH2 = ExtraListTop + ExtraListH - listTop2;
            if (listH2 < UI.S(20)) listH2 = UI.S(20);

            Region old = g.Clip;
            g.Clip = new Region(new Rectangle(0, listTop2, UI.W, listH2));

            if (Comments.Count == 0)
            {
                if (ExtraLoading) UI.LoadingBlock(g, UI.W / 2, listTop2 + listH2 / 2 - UI.S(14), SpinPhase, "正在加载…");
                else UI.TextC(g, "还没有评论", UI.FList, UI.Dim, UI.W / 2, ExtraListTop + UI.S(20));
                g.Clip = new Region(new Rectangle(0, 0, UI.W, UI.H));
                return;
            }

            for (int i = 0; i < Comments.Count; i++)
            {
                CommentItem c = (CommentItem)Comments[i];
                int cy = listTop2 + i * CmtRowH - ExtraScroll;
                if (cy + CmtRowH < listTop2) continue;
                if (cy > listTop2 + listH2) break;

                UI.Fill(g, UI.ListBg, 0, cy, UI.W, CmtRowH);

                // 第一行：昵称 · LV · UP
                int nx = UI.S(6);
                string uname = c.Uname ?? "?";
                UI.Text(g, uname, UI.FSub, UI.Txt, nx, cy + UI.S(3));
                nx += TW(g, uname, UI.FSub) + UI.S(8);
                if (c.Level > 0)
                {
                    string lv = "LV" + c.Level;
                    UI.Text(g, lv, UI.FSub, Color.FromArgb(30, 90, 200), nx, cy + UI.S(3));
                    nx += TW(g, lv, UI.FSub) + UI.S(8);
                }
                if (c.IsUp)
                {
                    int uw = UI.S(20), uh = UI.S(13);
                    UI.Fill(g, Color.FromArgb(230, 60, 60), nx, cy + UI.S(4), uw, uh);
                    UI.TextC(g, "UP", UI.FSub, Color.White, nx + uw / 2, cy + UI.S(2));
                }

                // 正文最多两行
                int ly = cy + UI.S(20);
                int shown = 0;
                foreach (string ln in Wrap(g, c.Message ?? "", UI.FSub, textW, 2))
                {
                    UI.Text(g, ln, UI.FSub, UI.Txt, UI.S(6), ly);
                    ly += UI.S(16);
                    shown++;
                    if (shown >= 2) break;
                }

                // 第四行：时间 · IP · N条回复 …… 赞
                string meta = CommentFmt.Meta(c);
                UI.Text(g, Clip(g, meta, UI.FSub, textW - UI.S(64)), UI.FSub, UI.Dim, UI.S(6), cy + UI.S(58));
                UI.TextR(g, "赞 " + c.Like, UI.FSub, UI.Dim, ListW - UI.S(4), cy + UI.S(58));
                UI.Dotted(g, UI.S(6), cy + CmtRowH - UI.K, UI.W - UI.S(12), Color.FromArgb(190, 190, 190));
            }
            g.Clip = new Region(new Rectangle(0, 0, UI.W, UI.H));

            // 滚动条（参数是拇指高度和位置的绝对值）
            if (ExMaxScroll > 0)
            {
                int thumbH = ExtraListH * ExtraListH / contentH;
                if (thumbH < UI.S(24)) thumbH = UI.S(24);
                int track = ExtraListH - thumbH;
                int thumbY = ExtraListTop + (ExMaxScroll == 0 ? 0 : track * ExtraScroll / ExMaxScroll);
                UI.Scrollbar(g, ListW, ExtraListTop, ExtraListH, thumbH, thumbY);
            }

            // 操作菜单：屏幕正中，四个分明的按钮
            if (CmtMenu && CmtMenuItems.Length > 0)
            {
                int n = CmtMenuItems.Length;
                CmtMenuW = UI.S(160);
                CmtMenuH = UI.S(28);
                int gap = UI.S(4);
                int panelH = n * CmtMenuH + (n - 1) * gap + UI.S(16);
                int px = (UI.W - CmtMenuW) / 2;
                int py = (UI.H - UI.S(26) - panelH) / 2;

                UI.Fill(g, Color.FromArgb(80, 80, 80), px + UI.S(3), py + UI.S(3), CmtMenuW, panelH);
                UI.Fill(g, UI.Face, px, py, CmtMenuW, panelH);
                UI.Fill(g, Color.FromArgb(120, 120, 120), px, py, CmtMenuW, UI.K);
                UI.Fill(g, Color.FromArgb(120, 120, 120), px, py + panelH - UI.K, CmtMenuW, UI.K);

                for (int k = 0; k < n && k < 8; k++)
                {
                    int by = py + UI.S(8) + k * (CmtMenuH + gap);
                    CmtMenuX[k] = px + UI.S(8);
                    CmtMenuY[k] = by;
                    UI.Raised(g, CmtMenuX[k], by, CmtMenuW - UI.S(16), CmtMenuH);
                    UI.TextC(g, CmtMenuItems[k], UI.FList, UI.Txt,
                             CmtMenuX[k] + (CmtMenuW - UI.S(16)) / 2, by + UI.S(4));
                }
                CmtMenuW -= UI.S(16);      // 命中区域和按钮一致
            }
        }

        /// <summary>单条评论的完整内容页（长评论在这里全文可读）。</summary>
        void DrawCommentDetail(Graphics g)
        {
            int y = UI.TitleBar(g, "评论详情");
            UI.Fill(g, UI.ListBg, 0, y, UI.W, UI.H - UI.S(26) - y);
            ExtraListTop = y;
            ExtraListH = UI.H - UI.S(26) - y;

            CommentItem c = CommentDetail;
            if (c == null) { UI.TextC(g, "（没有内容）", UI.FList, UI.Dim, UI.W / 2, y + UI.S(20)); return; }

            int pad = UI.S(8);
            int textW = UI.W - pad * 2;
            int cy = y + UI.S(6) - ExtraScroll;

            Region old = g.Clip;
            g.Clip = new Region(new Rectangle(0, y, UI.W, ExtraListH));

            // 头部：昵称 + 等级 + UP
            int nx = pad;
            UI.Text(g, c.Uname ?? "?", UI.FList, UI.Txt, nx, cy);
            nx += TW(g, c.Uname, UI.FList) + UI.S(8);
            if (c.Level > 0)
            {
                string lv = "LV" + c.Level;
                UI.Text(g, lv, UI.FSub, Color.FromArgb(30, 90, 200), nx, cy + UI.S(2));
                nx += TW(g, lv, UI.FSub) + UI.S(8);
            }
            if (c.IsUp)
            {
                UI.Fill(g, Color.FromArgb(230, 60, 60), nx, cy + UI.S(2), UI.S(20), UI.S(13));
                UI.TextC(g, "UP", UI.FSub, Color.White, nx + UI.S(10), cy);
            }
            cy += UI.S(20);

            UI.Text(g, CommentFmt.Meta(c), UI.FSub, UI.Dim, pad, cy);
            cy += UI.S(18);
            UI.TextR(g, "赞 " + c.Like, UI.FSub, UI.Dim, UI.W - pad, cy - UI.S(18));
            UI.Dotted(g, pad, cy, UI.W - pad * 2, Color.FromArgb(180, 180, 180));
            cy += UI.S(8);

            // 正文全文（不限行数）
            int lines = 0;
            foreach (string ln in Wrap(g, c.Message ?? "", UI.FList, textW, 200))
            {
                UI.Text(g, ln, UI.FList, UI.Txt, pad, cy);
                cy += UI.S(18);
                lines++;
            }

            g.Clip = new Region(new Rectangle(0, 0, UI.W, UI.H));

            int contentH = (cy + ExtraScroll) - y + UI.S(10);
            ExMaxScroll = contentH > ExtraListH ? contentH - ExtraListH : 0;
            if (ExtraScroll > ExMaxScroll) ExtraScroll = ExMaxScroll;
            if (ExtraScroll < 0) ExtraScroll = 0;
            if (ExMaxScroll > 0)
            {
                int thumbH = ExtraListH * ExtraListH / contentH;
                if (thumbH < UI.S(24)) thumbH = UI.S(24);
                int track = ExtraListH - thumbH;
                int thumbY = ExtraListTop + track * ExtraScroll / ExMaxScroll;
                UI.Scrollbar(g, ListW, ExtraListTop, ExtraListH, thumbH, thumbY);
            }
        }

        /// <summary>"我的"页：只有不需要登录的入口。</summary>
        public IntBag MineRowY = new IntBag();
        public int MineCount;

        void DrawMine(Graphics g)
        {
            int y = UI.TitleBar(g, "我的");
            UI.Fill(g, UI.ListBg, 0, y, UI.W, UI.H - UI.S(26) - y);
            int cy = y + UI.S(2);
            MineRowY.Reset();

            string[] labels = {
                Settings.SignedIn ? "账号：已登录" : "登录",
                "播放历史", "稍后再看", "收藏夹", "追番", "追剧",
                "关注的人", "粉丝", "我的下载", "设置", "关于"
            };
            int[] icons = {
                Icons.PERSON, Icons.MENU, Icons.STAR, Icons.FOLDER, Icons.VIDEO, Icons.VIDEO,
                Icons.PERSON, Icons.PERSON, Icons.DOWN, Icons.GEAR, Icons.FLAG
            };
            MineCount = labels.Length;
            int rh = UI.S(28);
            for (int i = 0; i < labels.Length; i++)
            {
                MineRowY[i] = cy;
                UI.Fill(g, UI.ListBg, 0, cy, UI.W, rh);
                UI.Dotted(g, UI.S(28), cy + rh - UI.K, UI.W - UI.S(36), Color.FromArgb(200, 200, 200));
                Icons.Draw(g, icons[i], UI.S(6), cy + UI.S(6), UI.K);
                UI.Text(g, labels[i], UI.FList, UI.Txt, UI.S(28), cy + UI.S(5));
                cy += rh;
            }
        }

        // 详情页底部功能条
        public int ActY, ActH, ActW;
        public int DetailSec;      // 0=全部 1=只看简介 2=只看分P
        public int DetailScroll, DetailMax;
        public string PubDate = "";
        public bool DLiked;          // 已点赞
        // 收藏夹选择框
        public bool FavPicker;
        public int FavCount;
        public bool FavLoading;
        public int FavScroll;         // 选择框滚动偏移
        public int FavListTop, FavListH, FavRowH2, FavMaxScroll;          // 该视频被收进几个夹子（-1 未知）
        public string[] FavNames = new string[0];
        public string[] FavIds = new string[0];
        public bool[] FavChecked = new bool[0];
        public IntBag FavRowY = new IntBag();
        public int FavPanelX, FavPanelY, FavPanelW, FavPanelH, FavCloseX, FavCloseY, FavCloseW, FavCloseH;
        // 投币数量选择框
        public bool CoinPicker;
        public bool HistOnline;            // 观看历史：false=本地 true=在线
        public int HistTabX, HistTab2X, HistTabY, HistTabW, HistTabH;
        public long CoinBalance = -1;      // -1 = 还没查到
        public int CoinX, CoinY, CoinW, CoinH;
        public int Coin1X, Coin1Y, Coin1W, Coin1H;
        public int Coin2X, Coin2Y, Coin2W, Coin2H;
        public int CoinCX, CoinCY, CoinCW, CoinCH;
        public bool DFaved;          // 已收藏
        public IntBag ActHit = new IntBag();

        // 设置页可点击行：记录每行的 y 和用途
        public IntBag SetRowY = new IntBag();
        public string SetCacheText = "";

        static string QnName(int qn)
        {
            if (qn <= 16) return "360P";
            if (qn <= 32) return "480P";
            if (qn <= 64) return "720P";
            if (qn <= 80) return "1080P";
            return "自动";
        }

        void DrawSettings(Graphics g)
        {
            int y = UI.TitleBar(g, "设置");
            UI.Fill(g, UI.ListBg, 0, y, UI.W, UI.H - UI.S(26) - y);
            int cy = y + UI.S(2);
            SetRowY.Reset();

            cy = SetGroup(g, cy, "播放");
            SetRowY[0] = cy; cy = SetRow(g, cy, Icons.PLAY, "播放方式", 1,
                Settings.PlayMode == 0 ? "在线播放" : "下载后播");
            SetRowY[1] = cy; cy = SetRow(g, cy, Icons.VIDEO, "清晰度", 1, QnName(Settings.Quality));

            cy = SetGroup(g, cy, "缓存");
            SetRowY[2] = cy; cy = SetRow(g, cy, Icons.FOLDER, "缓存上限", 1,
                Settings.CacheMB == 0 ? "不限制" : Settings.CacheMB + " MB");
            SetRowY[3] = cy; cy = SetRow(g, cy, Icons.FOLDER, "自动清理", Settings.AutoClean ? 0 : 4, null);
            SetRowY[4] = cy; cy = SetRow(g, cy, Icons.VIDEO, SetCacheText ?? "", 3, "");
            SetRowY[5] = cy; cy = SetRow(g, cy, Icons.GEAR, "清空缓存", 5, "清理");

            cy = SetGroup(g, cy, "界面");
            SetRowY[6] = cy; cy = SetRow(g, cy, Icons.GEAR, "省内存模式", Settings.LowMem ? 0 : 4, null);
            SetRowY[7] = cy; cy = SetRow(g, cy, Icons.MENU, "退出需确认", Settings.ExitConfirm ? 0 : 4, null);
            SetRowY[8] = cy; cy = SetRow(g, cy, Icons.FLAG, Settings.SignedIn ? "退出登录" : "登录", 6, Settings.SignedIn ? "退出" : "登录");
            SetRowY[9] = cy; cy = SetRow(g, cy, Icons.VIDEO, "屏幕诊断", Settings.DebugOverlay ? 0 : 4, null);

        }

        /// <summary>2006 风格的分组标题：灰色横条 + 底部 1px 暗线。</summary>
        int SetGroup(Graphics g, int y, string label)
        {
            int h = UI.S(17);
            UI.Fill(g, UI.FaceD, 0, y, UI.W, h);
            UI.Fill(g, Color.FromArgb(150, 150, 150), 0, y + h - UI.K, UI.W, UI.K);
            UI.Text(g, label, UI.FSmallB, UI.Txt, UI.S(8), y + UI.S(3));
            return y + h;
        }

        /// <summary>设置项行（图标 + 文字 + 右侧控件）。kind: 0勾选 4未勾选 1下拉 3静态 5/6/7按钮</summary>
        int SetRow(Graphics g, int y, int icon, string label, int kind, string value)
        {
            int h = UI.S(26);
            bool sel = (y >= 0);
            Icons.Draw(g, icon, UI.S(6), y + (h - UI.S(16)) / 2, UI.K);
            UI.Text(g, Clip(g, label, UI.FList, UI.W - UI.S(150)), UI.FList, UI.Txt, UI.S(28), y + UI.S(5));
            UI.Dotted(g, UI.S(28), y + h - UI.K, UI.W - UI.S(36), Color.FromArgb(200, 200, 200));

            if (kind == 0 || kind == 4)
            {
                int sz = UI.S(14);
                UI.Sunken(g, UI.W - UI.S(26), y + (h - sz) / 2, sz, sz, Color.White);
                if (kind == 0)
                {
                    int bx = UI.W - UI.S(26), by = y + (h - sz) / 2;
                    UI.Line(g, Color.FromArgb(20, 20, 20), bx + UI.S(3), by + sz / 2, bx + sz / 2 - UI.K, by + sz - UI.S(4));
                    UI.Line(g, Color.FromArgb(20, 20, 20), bx + sz / 2 - UI.K, by + sz - UI.S(4), bx + sz - UI.S(3), by + UI.S(3));
                }
            }
            else if (kind == 1)
            {
                int bw = UI.S(88), bh = UI.S(18);
                int bx = UI.W - bw - UI.S(18), by = y + (h - bh) / 2;
                UI.Sunken(g, bx, by, bw, bh, Color.White);
                UI.Text(g, Clip(g, value ?? "", UI.FSub, bw - UI.S(6)), UI.FSub, UI.Txt, bx + UI.S(3), by + UI.S(1));
                UI.Raised(g, bx + bw, by, UI.S(16), bh);
                UI.FillTriangle(g, Color.FromArgb(20, 20, 20), bx + bw + UI.S(4), by + UI.S(6), UI.S(8), UI.S(5));
            }
            else if (kind >= 5)
            {
                int bw = UI.S(56), bh = UI.S(19);
                int bx = UI.W - bw - UI.S(18), by = y + (h - bh) / 2;
                UI.Raised(g, bx, by, bw, bh);
                UI.TextC(g, value ?? "…", UI.FSub, UI.Txt, bx + bw / 2, by + UI.S(2));
            }
            else
            {
                UI.TextR(g, value ?? "", UI.FSub, UI.Dim, UI.W - UI.S(10), y + UI.S(8));
            }
            return y + h;
        }

        int Group(Graphics g, int y, string label)
        {
            UI.Fill(g, UI.FaceD, 0, y, UI.W, UI.S(16));
            UI.Text(g, label, UI.FSmallB, UI.Txt, UI.S(4), y + UI.S(3));
            return y + UI.S(20);
        }

        /// <summary>kind: 0=复选 1=下拉 2=按钮 3=静态文本</summary>
        int Row(Graphics g, int y, string label, int kind, string value)
        {
            UI.Text(g, label, UI.FList, UI.Txt, UI.S(12), y + UI.S(4));
            if (kind == 0 || kind == 4)
            {
                int sz = UI.S(13);
                UI.Sunken(g, UI.W - UI.S(23), y + UI.S(3), sz, sz, Color.White);
                int bx = UI.W - UI.S(23), by = y + UI.S(3);
                if (kind == 4) return y + UI.S(22);
                UI.Line(g, Color.FromArgb(20, 20, 20), bx + UI.S(3), by + sz / 2, bx + sz / 2 - UI.K, by + sz - UI.S(4));
                UI.Line(g, Color.FromArgb(20, 20, 20), bx + sz / 2 - UI.K, by + sz - UI.S(4), bx + sz - UI.S(3), by + UI.S(3));
            }
            else if (kind == 1)
            {
                UI.Sunken(g, UI.W - UI.S(64), y + UI.S(2), UI.S(40), UI.S(16), Color.White);
                UI.Text(g, value, UI.FSub, UI.Txt, UI.W - UI.S(61), y + UI.S(3));
                UI.Raised(g, UI.W - UI.S(23), y + UI.S(2), UI.S(16), UI.S(16));
                UI.FillTriangle(g, Color.FromArgb(20, 20, 20),
                    UI.W - UI.S(19), y + UI.S(8), UI.S(8), UI.S(5));
            }
            else if (kind == 2)
            {
                UI.Raised(g, UI.W - UI.S(52), y + UI.S(2), UI.S(44), UI.S(16));
                UI.TextC(g, "浏览…", UI.FSub, UI.Txt, UI.W - UI.S(30), y + UI.S(4));
            }
            else if (kind == 5)
            {
                UI.Raised(g, UI.W - UI.S(52), y + UI.S(2), UI.S(44), UI.S(16));
                UI.TextC(g, "清理", UI.FSub, UI.Txt, UI.W - UI.S(30), y + UI.S(4));
            }
            else
            {
                UI.TextR(g, value, UI.FSub, UI.Dim, UI.W - UI.S(6), y + UI.S(4));
            }
            return y + UI.S(21);
        }

        // ---------------- 文本工具
        public string Clip(Graphics g, string s, Font f, int maxw)
        {
            if (UI.TextW(g, s, f) <= maxw) return s;
            string t = s;
            while (t.Length > 0 && UI.TextW(g, t, f) > maxw) t = t.Substring(0, t.Length - 1);
            return t;
        }

        public List<string> Wrap(Graphics g, string s, Font f, int maxw, int maxLines)
        {
            List<string> res = new List<string>();
            string cur = "";
            foreach (char ch in s)
            {
                string next = cur + ch;
                if (UI.TextW(g, next, f) <= maxw) cur = next;
                else
                {
                    res.Add(cur);
                    cur = ch.ToString();
                    if (res.Count == maxLines) return res;
                }
            }
            if (res.Count < maxLines && cur.Length > 0) res.Add(cur);
            return res;
        }
    }
}
