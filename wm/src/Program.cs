using System;
using System.Drawing;
using System.Collections;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using OldBiliRetro.Crypto;

namespace OldBiliRetro
{
    /// <summary>我们自己用 LLVM 编出来的 ARM 原生 DLL（DirectShow 播放器内核）。</summary>
    static class NativeArm
    {
        [DllImport("obarm.dll")]
        public static extern int TestAdd(int a, int b);

        [DllImport("obarm.dll")]
        public static extern int TestMul(int a, int b);
    }

    static class Native
    {

        public const int SHFS_SHOWTASKBAR = 0x0001;
        public const int SHFS_HIDETASKBAR = 0x0002;
        public const int SHFS_SHOWSIPBUTTON = 0x0004;
        public const int SHFS_HIDESIPBUTTON = 0x0008;
        public const int SHFS_SHOWSTARTICON = 0x0010;
        public const int SHFS_HIDESTARTICON = 0x0020;

        [DllImport("coredll.dll")]
        public static extern int SHFullScreen(IntPtr hwnd, int state);

        [DllImport("coredll.dll")]
        public static extern int SipShowIM(int dwFlags);   // 0 = SIPF_OFF

        [DllImport("coredll.dll")]
        public static extern int GetSystemMetrics(int index);

        [DllImport("coredll.dll")]
        public static extern IntPtr SetMenu(IntPtr hWnd, IntPtr hMenu);

        [DllImport("coredll.dll")]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
            int x, int y, int cx, int cy, uint flags);

        [DllImport("coredll.dll", SetLastError = true)]
        public static extern int GetModuleFileName(IntPtr hModule, System.Text.StringBuilder buf, int size);
    }

    public class MainForm : Form
    {
        readonly App app = new App();
        Bitmap buf;
        Graphics bg;
        System.Windows.Forms.Timer tick;
        volatile bool netReady;
        volatile string netLine;
        static volatile bool strictOk;
        static volatile bool tlsOk;
        static string[][] pendingItems;
        static volatile bool itemsReady;
        static volatile string loadErr;

        // ---- 触屏手势状态
        static bool pressedList, pressedBar, dragging;
        static int pressX, pressY, dragStart;
        static int pageNum = 1;
        static volatile string[][] moreItems;
        static volatile bool moreReady;

        // ---- 详情页
        static volatile string[][] detailPages;
        // 每个附加页各自存结果，避免后台线程互相覆盖（评论/相关/作者曾互相串台）
        // 附加页数据：按页号存字典，不再用定长数组（避免越界导致静默退出）
        static readonly Hashtable exRowsH = new Hashtable();
        static readonly Hashtable exSubsH = new Hashtable();
        static readonly Hashtable exIdsH = new Hashtable();
        static readonly Hashtable exErrH = new Hashtable();
        static readonly Hashtable exReadyH = new Hashtable();

        static string[] ExRows(int pg) { object v = exRowsH[pg]; return v == null ? null : (string[])v; }
        static string[] ExSubs(int pg) { object v = exSubsH[pg]; return v == null ? null : (string[])v; }
        static string[] ExIds(int pg) { object v = exIdsH[pg]; return v == null ? null : (string[])v; }
        static string ExErr(int pg) { object v = exErrH[pg]; return v == null ? null : v.ToString(); }
        static bool ExReady(int pg) { return exReadyH[pg] != null; }
        static void SetExRows(int pg, string[] v) { exRowsH[pg] = v; }
        static void SetExSubs(int pg, string[] v) { exSubsH[pg] = v; }
        static void SetExIds(int pg, string[] v) { exIdsH[pg] = v; }
        static void SetExErr(int pg, string v) { exErrH[pg] = v; }
        static void SetExReady(int pg, bool v) { if (v) exReadyH[pg] = 1; else exReadyH.Remove(pg); }
        static bool forceDownload;
        static int settingsFrom = 0;
        static volatile string dAid, dUpName, dBvid, dPubDate;
        static long dUpMid;
        static volatile string dTitle, dMeta, dDesc, dErr;
        static volatile bool detailReady;
        static volatile string playMsg;
        static volatile string playUrl;
        static volatile bool playReady;

        public MainForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            BackColor = UI.Face;
            Text = "OldBiliRetro";
            KeyPreview = true;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            try
            {
                Native.SHFullScreen(Handle,
                    Native.SHFS_HIDETASKBAR | Native.SHFS_HIDESTARTICON | Native.SHFS_HIDESIPBUTTON);
                // 底部那条 36px 是系统的软键栏（菜单栏），清掉它才能真的铺满 800
                try { Native.SetMenu(Handle, IntPtr.Zero); } catch { }
                Native.SetWindowPos(Handle, IntPtr.Zero, 0, 0,
                    Native.GetSystemMetrics(0), Native.GetSystemMetrics(1), 0x0040 | 0x0020);
            }
            catch { }

            // 以真实客户区为准：系统软键栏占掉的高度不能画进去，否则底部被裁掉
            int w = ClientSize.Width;
            int h = ClientSize.Height;
            if (w < 100 || h < 100)
            {
                w = Native.GetSystemMetrics(0);
                h = Native.GetSystemMetrics(1);
            }
            if (w <= 0 || h <= 0) { w = Screen.PrimaryScreen.Bounds.Width; h = Screen.PrimaryScreen.Bounds.Height; }

            int k = (w >= 480 && h >= 720) ? 2 : 1;
            UI.Init(k, w, h);
            Icons.OverrideDir = AppDir() + "\\data\\icons";
            buf = new Bitmap(w, h);
            bg = Graphics.FromImage(buf);
            Render();

            Settings.Load(AppDir() + "\\data");
            SearchHistory.Load(AppDir() + "\\data");
            History.Load(AppDir() + "\\data");
            Nav.Reset(0);
            app.Page = 0;
            app.History = SearchHistory.All();
            Log("settings dir=" + (Settings.Dir ?? "?") + " qn=" + Settings.Quality
                + " cache=" + Settings.CacheMB + "MB autoclean=" + Settings.AutoClean);
            if (Settings.AutoClean)
            {
                int del = Cache.Clean(AppDir() + "\\data\\cache", Settings.CacheMB);
                if (del > 0) Log("启动清理缓存，删除 " + del + " 个");
            }



            Log("插件目录: " + (Settings.PlayerExe ?? "（尚未扫描，后台查找中）"));
            if (Settings.PlayerExe == null)
            {
                System.Threading.Thread pt = new System.Threading.Thread(delegate ()
                {
                    try
                    {
                        string pv = FindPlayer();
                        Log("后台找到播放器: " + (pv ?? "（无）"));
                    }
                    catch { }
                });
                pt.IsBackground = true;
                pt.Start();
            }

            app.Loading = true;
            app.Say("已就绪 " + w + "x" + h + "  k=" + k, 3);
            Render();
            Log(Session.SelfTest());
            Log(Certs.Report());
            // 窗口稳定后再校准一次：SetMenu/SHFullScreen 生效后客户区可能又变了
            try
            {
                System.Windows.Forms.Timer fix = new System.Windows.Forms.Timer();
                fix.Interval = 600;
                fix.Tick += delegate
                {
                    fix.Enabled = false;
                    int cw = ClientSize.Width, ch = ClientSize.Height;
                    if (cw > 0 && ch > 0 && (cw != UI.W || ch != UI.H))
                    {
                        UI.Init((cw >= 480 && ch >= 720) ? 2 : 1, cw, ch);
                        buf = new Bitmap(cw, ch);
                        bg = Graphics.FromImage(buf);
                        Log("重新适配屏幕 " + cw + "x" + ch);
                        Render();
                    }
                };
                fix.Enabled = true;
            }
            catch { }

            Log(string.Format("boot {0:yyyy-MM-dd HH:mm:ss}  screen={1}x{2} client={3}x{4} k={5} dir={6}",
                DateTime.Now, w, h, ClientSize.Width, ClientSize.Height, k, AppDir()));

            try { AppDomain.CurrentDomain.UnhandledException += new UnhandledExceptionEventHandler(OnUnhandled); } catch { }

            Thread th = new Thread(NetSelfTest);
            th.IsBackground = true;
            th.Start();

            tick = new System.Windows.Forms.Timer();
            tick.Interval = 150;
            tick.Tick += delegate
            {
                bool need = false;
                if (app.Loading || app.DetailLoading || app.Downloading) { app.SpinPhase++; need = true; }
                if (dlRepaint)
                {
                    dlRepaint = false;
                    need = true;
                    if (!app.Downloading && app.DownloadActive)
                        app.Say("下载中 " + app.DlPct + "%", 0);   // 不自动消失
                }
                if (itemsReady)
                {
                    itemsReady = false;
                    app.Loading = false;
                    app.LoadError = null;
                    app.SetItems(pendingItems);
                    app.CanLoadMore = pendingItems.Length >= 20;
                    pageNum = 1;
                    homeItems = pendingItems;
                    homeSel = 0; homeScroll = 0;
                    NavState root = Nav.Top;
                    if (root != null && root.Kind == 0) root.Items = pendingItems;
                    need = true;
                }
                // 所有"附加页"都要在这里应用结果（新增页面记得加进来）
                int[] exPages = { 7, 8, 9, 10, 11, 13, 19 };
                for (int pi2 = 0; pi2 < exPages.Length; pi2++)
                {
                    int pg = exPages[pi2];
                    if (!ExReady(pg)) continue;
                    SetExReady(pg, false);
                    if (app.Page != pg) continue;      // 不是当前页就不动 UI
                    app.ExtraLoading = false;
                    NavState top = Nav.Top;
                    if (top != null && top.Kind == pg)
                    {
                        top.Rows = ExRows(pg);
                        top.Subs = ExSubs(pg);
                        top.Ids = ExIds(pg);
                    }
                    if (pg == 10 && !app.HistOnline) { /* 在线结果回来时已切到本地，只留缓存不动界面 */ }
                    else
                    {
                        app.ExtraRows = ExRows(pg) ?? new string[0];
                        app.ExtraSubs = ExSubs(pg) ?? new string[0];
                    }
                    if (app.ExtraRows.Length == 0 && ExErr(pg) != null) app.Say(ExErr(pg), 3);
                    need = true;
                }
                if (qrDone)
                {
                    qrDone = false;
                    if (qrErr != null) { app.LoginStatus = "生成失败：" + qrErr; Log("二维码失败 " + qrErr); }
                    else
                    {
                        app.QrBitmap = BuildQrBitmap(qrUrl);
                        app.LoginStatus = qrStatus ?? "请用哔哩哔哩手机客户端扫描二维码";
                        qrStatus = null;
                        qrPollAt = Environment.TickCount + 1500;
                    }
                    need = true;
                }
                if (loginDone)
                {
                    loginDone = false;
                    RefreshProfile();
                    GoBack();                 // 登录完自动退回"我的"
                    need = true;
                }
                if (profReady)
                {
                    profReady = false;
                    app.ProfName = profName ?? "";
                    app.ProfMid = profMid ?? "";
                    app.ProfLevel = profLevel ?? "";
                    need = true;
                }
                if (qrStatus != null) { app.LoginStatus = qrStatus; qrStatus = null; need = true; }
                if (app.Page == 14 && qrKey != null && !qrPolling
                    && Environment.TickCount - qrPollAt >= 0)
                {
                    qrPollAt = Environment.TickCount + 2000;
                    PollQr();
                }
                if (searchReady && Environment.TickCount - searchMinUntil < 0) need = true;   // 还没到最短显示时间
                else if (searchReady)
                {
                    searchReady = false;
                    app.Loading = false;
                    if (searchItems == null || searchItems.Length == 0)
                    {
                        app.SetItems(new string[0][]);
                        app.LoadError = searchErr ?? ("没有找到“" + (searchWord ?? "") + "”");
                    }
                    else
                    {
                        app.SetItems(searchItems);
                        app.CanLoadMore = false;
                        app.LoadError = null;
                    }
                    need = true;
                }
                if (coinBalReady)
                {
                    coinBalReady = false;
                    app.CoinBalance = coinBalValue;
                    need = true;
                }
                if (favPickerReady)
                {
                    favPickerReady = false;
                    app.FavPicker = true;
                    app.FavLoading = false;
                    app.FavNames = favPickerNames;
                    app.FavIds = favPickerIds;
                    app.FavChecked = favPickerChecked;
                    app.FavCount = favPickerCount;
                    app.FavLoading = false;
                    need = true;
                }
                if (favPickerRedraw)
                {
                    favPickerRedraw = false;
                    app.FavChecked = favPickerChecked;
                    need = true;
                }
                if (actDone)
                {
                    actDone = false;
                    app.Say(actMsg ?? "?", 3);
                    need = true;
                }
                if (likeDone)
                {
                    likeDone = false;
                    app.Say(likeMsg ?? "?", 3);
                    if (reloadAfterPost)
                    {
                        reloadAfterPost = false;
                        if (lastPostedText != null)
                        {
                            long newRpid = 0;
                            try { newRpid = long.Parse(lastPostedRpid ?? "0"); } catch { }
                            CommentItem me = new CommentItem();
                            me.Rpid = newRpid > 0 ? newRpid.ToString() : "";
                            me.Uname = Session.Get("uname") ?? "我";
                            me.Message = lastPostedText;
                            me.TimeText = "刚刚";
                            me.Like = "0";
                            me.Ip = "";
                            me.ReplyCount = 0;
                            if (app.Page == 7 && cmtRoot != null) cmtItems.Add(me);
                            if (cmtRoot == null) pinnedCmt = me;
                            lastPostedText = null;
                        }
                        // 回复了某条评论 -> 进它的楼中楼；发新评论 -> 回第一页
                        if (replyTarget != null && replyAfterRpid != null && replyAfterRpid.Length > 0)
                        {
                            CommentItem anchor = null;
                            if (app.Comments != null)
                                for (int i = 0; i < app.Comments.Count; i++)
                                {
                                    CommentItem x = (CommentItem)app.Comments[i];
                                    if (x.Rpid == replyAfterRpid) { anchor = x; break; }
                                }
                            if (anchor != null) { OpenSubReplies(anchor); }
                            else if (app.Page == 7 && cmtRoot != null) ReloadSubReplies();
                        }
                        else if (app.Page == 7)
                        {
                            cmtNextPage = 1; cmtHasMore = true;
                            cmtItems.Clear();
                            LoadComments(1);
                        }
                    }
                    need = true;
                }
                if (cmtReady)
                {
                    cmtReady = false;
                    app.ExtraLoading = false;
                    // 自己刚发的评论先钉在最前（热度排序时它没赞，本来会排在最后）
                    ArrayList shown = new ArrayList(cmtItems);
                    if (pinnedCmt != null)
                    {
                        bool dup = false;
                        for (int zi = 0; zi < shown.Count; zi++)
                        {
                            CommentItem zc = (CommentItem)shown[zi];
                            if (zc.Rpid == pinnedCmt.Rpid && zc.Rpid.Length > 0) { dup = true; break; }
                            if (zc.Message == pinnedCmt.Message) { dup = true; break; }
                        }
                        if (!dup) shown.Insert(0, pinnedCmt);
                    }
                    app.Comments = shown;
                    app.CommentTotal = cmtTotal;
                    if (cmtRoot != null && cmtTotal > 0)
                    {
                        app.ExtraTitle = "回复 " + cmtTotal + "条";
                        NavState nt = Nav.Top;
                        if (nt != null && nt.Kind == 7) nt.Title = app.ExtraTitle;
                    }
                    NavState ctop = Nav.Top;
                    if (ctop != null && ctop.Kind == 7)
                    {
                        ctop.CommentList = new ArrayList(cmtItems);
                        ctop.CmtRootValue = cmtRoot;
                        ctop.CmtSortValue = cmtSort;
                    }
                    if (app.Page == 7 && cmtItems.Count == 0 && cmtErr != null) app.Say(cmtErr, 3);
                    need = true;
                }
                if (dlReady)
                {
                    dlReady = false;
                    app.Say(dlMsg ?? "?", 4);
                    need = true;
                    if (dlFile != null && !app.DownloadActive)
                    {
                        string f = dlFile;
                        dlFile = null;
                        try
                        {
                            Log("下载完成 " + f);
                            app.Say("下载完成", 3);
                        }
                        catch (Exception ex) { Log("下载完成处理异常 " + ex.GetType().Name); }
                    }
                }
                if (playReady)
                {
                    playReady = false;
                    app.Say(playMsg ?? "?", 4);
                    need = true;
                }
                if (detailReady)
                {
                    detailReady = false;
                    app.ApplyDetail(dTitle, dMeta, dDesc, detailPages, dErr);
                    app.PubDate = dPubDate ?? "";
                app.DFaved = false;
                if (dAid != null) CheckLiked(dAid);
                    NavState top = Nav.Top;
                    if (top != null && top.Kind == 1)
                    {
                        top.Title2 = dTitle; top.Meta = dMeta; top.Desc = dDesc;
                        top.Bvid = dBvid; top.Parts = detailPages;
                        top.Aid = dAid == null ? 0 : long.Parse(dAid);
                        top.UpName = dUpName; top.UpMid = dUpMid;
                        top.PubDateValue = dPubDate;
                    }
                    need = true;
                }
                if (likedReady)
                {
                    likedReady = false;
                    if (likedItems != null)
                    {
                        app.SetItems(likedItems);
                        app.Say("点赞的视频 " + likedItems.Length + " 个", 2);
                        need = true;
                    }
                }
                if (moreReady)
                {
                    moreReady = false;
                    moreItems = moreItems ?? new string[0][];
                    app.AddItems(moreItems);
                    if (app.Page == 0) homeItems = app.Items;
                    need = true;
                    MaybeAutoLoad();
                }
                if (netReady)
                {
                    netReady = false;
                    app.Loading = false;
                    if (app.Items.Length == 0) app.LoadError = loadErr ?? "没有拿到数据";
                    app.Say(netLine, 8);
                    need = true;
                }
                if (app.Status != null) { app.Tick(); need = true; }
                if (searchBox != null && searchBox.Visible && app.Page != 0 && app.Page != 4 && app.Page != 5)
                {
                    searchBox.Visible = false;
                    try { Native.SipShowIM(0); } catch { }
                    need = true;
                }
                if (need) Render();
            };
            tick.Enabled = true;

            // 搜索输入框：平时隐藏，点搜索条时出现（会带出系统软键盘）
            searchBox = new System.Windows.Forms.TextBox();
            searchBox.Font = UI.FList;
            searchBox.Visible = false;
            searchBox.KeyDown += delegate (object o, KeyEventArgs ke)
            {
                if (ke.KeyCode == Keys.Enter) { ke.Handled = true; CommitSearch(); }
                else if (ke.KeyCode == Keys.Escape) { HideSearchInput(); }
            };
            Controls.Add(searchBox);
        }

        static void OnUnhandled(object sender, UnhandledExceptionEventArgs e)
        {
            try
            {
                Log("UNHANDLED " + (e.ExceptionObject == null ? "null" : e.ExceptionObject.GetType().Name));
            }
            catch { }
        }

        /// <summary>全部走自研 TLS：握手 + 自验证书 + 拉热门列表。</summary>
        void NetSelfTest()
        {
            string body = null, err = null;
            int st = 0;
            try
            {
                Log("net: 自研 TLS 起步（不用系统 Schannel，不依赖设备证书库）");
                TlsHttp.Log = delegate (string m) { Log("tls> " + m); };
                StreamProxy.Log = delegate (string m) { Log("proxy> " + m); };

                string bverr;
                if (!Bili.EnsureBuvid(out bverr)) Log("buvid 失败: " + bverr);
                else Log("buvid3=" + (Session.Get("buvid3") ?? "?"));
                Log("cookie=" + Bili.Cookie());

                bool personalized;
                body = Bili.HomeFeed(out personalized, out st, out err);
                homePersonalized = personalized;
                Log("首页信息流: " + (personalized ? "个性化推荐" : "热门"));
                if (body == null)
                {
                    Log("net FAIL " + err);
                    loadErr = err;
                    netLine = "网络失败";
                    netReady = true;
                    return;
                }
                Log("net OK status=" + st + " len=" + body.Length + " cert=" + TlsHttp.LastPeerCert);

                try
                {
                    string dir = AppDir() + "\\data";
                    using (System.IO.StreamWriter w = new System.IO.StreamWriter(dir + "\\last.json", false, System.Text.Encoding.UTF8))
                        w.Write(body);
                    Log("已写 data\\last.json (" + body.Length + " 字节)");
                }
                catch (Exception ex) { Log("dump 失败 " + ex.GetType().Name); }
                Log("body head: " + Net.Head(body, 120));
                object root = Json.Parse(body);
                int code = Json.I(root, "code");
                ArrayList list = homePersonalized ? Json.A(root, "data.item") : Json.A(root, "data.list");
                int n = list == null ? 0 : list.Count;
                Log("api code=" + code + " items=" + n + " listNull=" + (list == null));
                if (n == 0)
                {
                    loadErr = "接口返回 code=" + code + "，列表为空";
                    netLine = "没有数据";
                    netReady = true;
                    return;
                }
                ArrayList keep = new ArrayList();
                for (int i = 0; i < n; i++)
                {
                    Hashtable it = list[i] as Hashtable;
                    string bv2 = Json.S(it, "bvid");
                    if (bv2 == null) bv2 = Json.S(it, "id");
                    string ti = Json.S(it, "title");
                    if (bv2 == null || bv2.Length == 0 || !bv2.StartsWith("BV"))
                    {
                        Log("跳过无 BV 的条目: " + (ti ?? "?"));
                        continue;                      // 番剧/直播/活动位没有 BV 号，跳过
                    }
                    keep.Add(new string[] {
                        ti,
                        "UP:" + Json.S(it, "owner.name") + "　"
                            + FmtView(Json.I(it, "stat.view")) + "　"
                            + FmtDur(Json.I(it, "duration")),
                        bv2 });
                }
                if (keep.Count == 0)
                {
                    loadErr = "没有可播放的视频";
                    netLine = "没有数据";
                    netReady = true;
                    return;
                }
                string[][] items = new string[keep.Count][];
                for (int i = 0; i < keep.Count; i++) items[i] = (string[])keep[i];
                n = items.Length;
                pendingItems = items;
                itemsReady = true;
                netLine = "自研 TLS + 自验证书 OK";
            }
            catch (Exception e)
            {
                Log("net EX " + e.GetType().Name + " " + e.Message);
                netLine = "网络异常";
            }
            netReady = true;
        }

        static int Len(string s) { return s == null ? 0 : s.Length; }

        static string FmtView(int v)
        {
            if (v >= 10000) return (v / 10000) + "万";
            return v.ToString();
        }

        static string FmtDur(int sec)
        {
            if (sec <= 0) return "--:--";
            int m = sec / 60, s2 = sec % 60;
            if (m >= 60) return (m / 60) + ":" + (m % 60 < 10 ? "0" : "") + (m % 60) + ":" + (s2 < 10 ? "0" : "") + s2;
            return m + ":" + (s2 < 10 ? "0" : "") + s2;
        }

        /// <summary>EXE 所在目录。CF 上 Assembly.Location 不可用，只能这样拿。</summary>
        public static string AppDir()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder(260);
            Native.GetModuleFileName(IntPtr.Zero, sb, 260);
            string p = sb.ToString();
            int i = p.LastIndexOf('\\');
            return i > 0 ? p.Substring(0, i) : "\\";
        }

        static System.Diagnostics.Stopwatch logSw;

        public static void Log(string line)
        {
            try
            {
                if (logSw == null) logSw = System.Diagnostics.Stopwatch.StartNew();
                line = "[" + logSw.ElapsedMilliseconds.ToString().PadLeft(6) + "ms] " + line;
            }
            catch { }
            try
            {
                string dir = AppDir() + "\\data";
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                using (System.IO.StreamWriter sw = new System.IO.StreamWriter(dir + "\\boot.log", true))
                {
                    sw.WriteLine(line);
                }
            }
            catch { }
        }

        /// <summary>同步搬运整帧。Invalidate+OnPaint 是异步的，会造成撕裂。</summary>
        void Blit()
        {
            if (buf == null) return;
            using (Graphics g = CreateGraphics())
                g.DrawImage(buf, 0, 0);
        }

        void Render()
        {
            if (bg == null) return;
            app.Draw(bg);
            Blit();
        }

        /// <summary>滚动专用：只重画列表区，低配设备上这是"跟手"和"卡一秒"的区别。</summary>
        void RenderList()
        {
            if (bg == null) return;
            app.DrawList(bg);
            Blit();          // 整帧一次搬运，避免分区 blit 在接缝处撕裂
        }

        static int lastScrollRender;

        protected override void OnPaint(PaintEventArgs e)
        {
            if (buf == null) return;
            e.Graphics.DrawImage(buf, 0, 0);
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        /// <summary>全屏没生效、或系统软键条占了底部时，按真实客户区重建缓冲。</summary>
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (buf == null) return;
            int w = ClientSize.Width, h = ClientSize.Height;
            if (w <= 0 || h <= 0) return;
            if (w == buf.Width && h == buf.Height) return;
            UI.Init(UI.K, w, h);
            buf = new Bitmap(w, h);
            bg = Graphics.FromImage(buf);
            Render();
        }

        void StopPlayback()
        {
            StreamProxy.Stop();
            HideSip();
            Log("播放已停止");
        }

        /// <summary>播放页点击。</summary>
        void PlayerTap(int x, int y)
        {
            // 播放页目前只保留退出入口（DirectShow 已移除）
            if (PointIn(x, y, app.BtnBackX, app.BtnBackY, app.BtnBackW, app.BtnBackH))
            {
                GoBack();
            }
        }

        static bool PointIn(int x, int y, int rx, int ry, int rw, int rh)
        {
            return x >= rx && x < rx + rw && y >= ry && y < ry + rh;
        }

        /// <summary>所有"退出"入口都走这里：设置里可开关二次确认。</summary>
        void RequestExit()
        {
            if (Settings.ExitConfirm) { app.ConfirmExit = true; Render(); }
            else Close();
        }

        /// <summary>关掉输入面板按钮/面板（DirectShow 建窗口后它会冒出来）。</summary>
        void HideSip()
        {
            try
            {
                // 不再用 SHFS_HIDESIPBUTTON：会永久干掉软键盘切换按钮，
                // 导致用户收起键盘后再也叫不出来。
                Native.SHFullScreen(Handle,
                    Native.SHFS_HIDETASKBAR | Native.SHFS_HIDESTARTICON);
            }
            catch { }
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            // 休眠唤醒后 TCP 连接和 DNS 都失效，主动清掉，避免第一请求失败
            try
            {
                int now = Environment.TickCount;
                if (lastActiveAt != 0 && now - lastActiveAt > 30000)
                {
                    EndpointCache.Drop();
                    Log("唤醒（闲置 " + ((now - lastActiveAt) / 1000) + " 秒），已重置网络连接");
                }
                lastActiveAt = now;
            }
            catch { }
            HideSip();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);

            // 下载框（只在显示时拦截点击；点"后台"可以继续用别的功能）
            if (app.Downloading && app.DownloadActive)
            {
                if (PointIn(e.X, e.Y, app.BtnCancelX, app.BtnCancelY, app.BtnCancelW, app.BtnCancelH))
                {
                    HttpDownload.Cancel = true;
                    Log("用户取消下载");
                    app.Say("正在取消…", 2);
                    return;
                }
                if (PointIn(e.X, e.Y, app.BtnBgX, app.BtnBgY, app.BtnBgW, app.BtnBgH))
                {
                    app.Downloading = false;      // 只隐藏对话框，下载继续
                    app.Say("后台下载中，点状态栏可查看", 3);
                    Render();
                    return;
                }
                return;
            }

            // 后台下载时，点底部状态栏把进度框叫回来
            if (app.DownloadActive && !app.Downloading && e.Y >= UI.H - UI.S(26))
            {
                app.Downloading = true;
                Render();
                return;
            }

            // 退出确认框优先处理
            if (app.ConfirmExit)
            {
                if (e.X >= app.ExitYesX && e.X < app.ExitYesX + app.ExitYesW
                    && e.Y >= app.ExitYesY && e.Y < app.ExitYesY + app.ExitYesH)
                {
                    Log("确认退出");
                    Close();
                }
                else if (e.X >= app.ExitNoX && e.X < app.ExitNoX + app.ExitNoW
                         && e.Y >= app.ExitNoY && e.Y < app.ExitNoY + app.ExitNoH)
                {
                    app.ConfirmExit = false;
                    Render();
                }
                return;
            }
            if (app.AskCopyDesc)
            {
                if (e.X >= app.CdYesX && e.X < app.CdYesX + app.CdYesW
                    && e.Y >= app.CdYesY && e.Y < app.CdYesY + app.CdYesH)
                {
                    app.AskCopyDesc = false;
                    try
                    {
                        System.Windows.Forms.Clipboard.SetDataObject(dDesc ?? "");
                        app.Say("简介已复制", 2);
                        Log("复制简介");
                    }
                    catch { app.Say("复制失败", 2); }
                    Render();
                }
                else if (e.X >= app.CdNoX && e.X < app.CdNoX + app.CdNoW
                         && e.Y >= app.CdNoY && e.Y < app.CdNoY + app.CdNoH)
                {
                    app.AskCopyDesc = false;
                    Render();
                }
                return;
            }

            if (app.AskLogout)
            {
                if (e.X >= app.LgYesX && e.X < app.LgYesX + app.LgYesW
                    && e.Y >= app.LgYesY && e.Y < app.LgYesY + app.LgYesH)
                {
                    app.AskLogout = false;
                    Logout();
                }
                else if (e.X >= app.LgNoX && e.X < app.LgNoX + app.LgNoW
                         && e.Y >= app.LgNoY && e.Y < app.LgNoY + app.LgNoH)
                {
                    app.AskLogout = false;
                    Render();
                }
                return;
            }


            // 投币数量选择框
            if (app.CoinPicker)
            {
                if (e.X >= app.Coin1X && e.X < app.Coin1X + app.Coin1W
                    && e.Y >= app.Coin1Y && e.Y < app.Coin1Y + app.Coin1H)
                {
                    app.CoinPicker = false;
                    Render();
                    CoinVideo(1);
                    return;
                }
                if (e.X >= app.Coin2X && e.X < app.Coin2X + app.Coin2W
                    && e.Y >= app.Coin2Y && e.Y < app.Coin2Y + app.Coin2H)
                {
                    if (app.CoinBalance == 0) { app.Say("没有硬币了", 2); Render(); return; }
                    if (app.CoinBalance == 1) { app.Say("只剩 1 枚硬币，改为投 1 枚", 2); }
                    int cnt = app.CoinBalance == 1 ? 1 : 2;
                    app.CoinPicker = false;
                    Render();
                    CoinVideo(cnt);
                    return;
                }
                if (e.X >= app.CoinCX && e.X < app.CoinCX + app.CoinCW
                    && e.Y >= app.CoinCY && e.Y < app.CoinCY + app.CoinCH)
                    app.CoinPicker = false;
                else if (e.X < app.CoinX || e.X > app.CoinX + app.CoinW
                      || e.Y < app.CoinY || e.Y > app.CoinY + app.CoinH)
                    app.CoinPicker = false;
                Render();
                return;
            }

            // 收藏夹选择框：按下只记录，抬起再判定（这样能拖动滚动）
            if (app.FavPicker)
            {
                favPressY = e.Y;
                favDragStart = app.FavScroll;
                favDragged = false;
                // 点右侧滚动条 = 直接调位置
                if (e.X >= app.FavPanelX + app.FavPanelW - UI.S(18))
                {
                    favBarDrag = true;
                    ScrollFavTo(e.Y);
                }
                return;
            }

            // 回复输入框：发送按钮 / 点别处收起
            if (replyBox != null && replyBox.Visible)
            {
                if (e.X >= app.ReplyBtnX && e.X < app.ReplyBtnX + app.ReplyBtnW
                    && e.Y >= app.ReplyBtnY && e.Y < app.ReplyBtnY + app.ReplyBtnH)
                {
                    SendReply();
                    return;
                }
                Rectangle rb = replyBox.Bounds;
                if (!(e.X >= rb.X && e.X < rb.X + rb.Width && e.Y >= rb.Y && e.Y < rb.Y + rb.Height))
                {
                    HideReplyBox();
                    Render();
                    return;
                }
            }

            int k = UI.K;
            int x = e.X, y = e.Y;

            // 搜索条：点输入框进入编辑，点右侧按钮直接搜
            if ((app.Page == 0 || app.Page == 4 || app.Page == 5) && app.SearchBoxW > 0
                && y >= app.SearchBoxY && y < app.SearchBoxY + app.SearchBoxH)
            {
                if (x >= app.SearchBoxX && x < app.SearchBoxX + app.SearchBoxW)
                {
                    if (app.Page != 5) OpenSearchPage();
                    else ShowSearchInput();
                    return;
                }
                if (x >= app.SearchBoxX + app.SearchBoxW)
                {
                    if (app.Page == 5)
                    {
                        if (searchBox != null && searchBox.Visible) CommitSearch();
                        else if (app.Keyword != null && app.Keyword.Length > 0) StartSearch(app.Keyword);
                        else ShowSearchInput();
                    }
                    else OpenSearchPage();
                    return;
                }
            }

            if (app.Page == 4 || app.Page == 5)
                Log("点击 p=" + app.Page + " x=" + x + " y=" + y
                    + " | 搜索框 y=" + app.SearchBoxY + ".." + (app.SearchBoxY + app.SearchBoxH)
                    + " | 页签 y=" + app.SearchTabY + ".." + (app.SearchTabY + app.SearchTabH)
                    + " | 历史条数=" + app.HistCount
                    + " 行0=" + (app.HistCount > 0 ? app.HistRowY[0] : -1)
                    + " 行高=" + app.HistRowH);

            // 搜索页：点类型页签
            if (app.Page == 5 && app.SearchTabH > 0
                && y >= app.SearchTabY && y < app.SearchTabY + app.SearchTabH)
            {
                int tw = UI.W / App.SearchTypeNames.Length;
                int ti = x / tw;
                if (ti < 0) ti = 0;
                if (ti >= App.SearchTypeNames.Length) ti = App.SearchTypeNames.Length - 1;
                if (app.SearchType != ti)
                {
                    HideSearchInput();
                    app.SearchType = ti;
                    Render();
                    if (app.Keyword != null && app.Keyword.Length > 0) StartSearch(app.Keyword);
                }
                return;
            }

            // 搜索页：点到空白处就把键盘收起来
            if (app.Page == 5 && searchBox != null && searchBox.Visible)
            {
                HideSearchInput();
                Render();
            }

            // 搜索页：点历史记录（按行高算，不依赖绘制时记下的坐标）
            if (app.Page == 5 && app.HistFirstY > 0 && app.HistCount > 0)
            {
                int idx = (y - app.HistFirstY) / app.HistRowH;
                if (y >= app.HistFirstY && idx >= 0 && idx < app.HistCount)
                {
                    int dw = UI.S(30), dh = UI.S(19);
                    int dx = UI.W - dw - UI.S(8);
                    int ry = app.HistFirstY + idx * app.HistRowH;
                    int dy = ry + (app.HistRowH - dh) / 2;
                    if (x >= dx && x < dx + dw && y >= dy && y < dy + dh)
                    {
                        SearchHistory.Remove(app.History[idx]);
                        app.History = SearchHistory.All();
                        Log("删除搜索历史 " + idx);
                    }
                    else
                    {
                        Log("点历史记录 " + idx + " -> " + app.History[idx]);
                        HideSearchInput();
                        StartSearch(app.History[idx]);
                        return;
                    }
                    Render();
                    return;
                }
            }

            int th = UI.S(26), tbh = UI.S(22), fh = UI.S(22);
            int softTop = UI.H - UI.S(26);

            if (y >= softTop)
            {
                if (x < UI.W / 2)
                {
                    if (app.Page == 0) OpenMine();
                    else if (app.Page == 1) Navigate(2);
                    else if (app.Page == 2) GoBack();
                    else if (app.Page == 5)
                    {
                        SearchHistory.Clear();
                        app.History = SearchHistory.All();
                        app.Say("已清空搜索历史", 2);
                        Render();
                    }
                    else if (app.Page == 6) Navigate(2);
                    else if (app.Page == 4)
                    {
                        if (Nav.PreviousKind == 5) GoBack();
                        else OpenSearchPage();
                    }
                }
                else
                {
                    if (app.Page == 3) StopPlayback();
                    if (Nav.CanGoBack) GoBack();
                    else RequestExit();
                }
                return;
            }

            if (y < th)
            {
                if (x > UI.W - UI.S(26)) { RequestExit(); return; }
                return;
            }

            if (app.Page == 0 || app.Page == 4)
            {
                if (y < th + tbh)
                {
                    int n = app.TabNames.Length;
                    int idx = (x - UI.S(1)) / ((UI.W - UI.S(2)) / n);
                    if (idx < 0) idx = 0;
                    if (idx >= n) idx = n - 1;
                    app.Tab = idx;
                    if (idx == 0) { if (app.Page != 0) { app.Page = 0; Render(); } }
                    else if (idx == 1) RequireLoginPage("动态");
                    else if (idx == 2) RequireLoginPage("消息");
                    else if (idx == 3) OpenMine();
                    else { ReloadHome(); }
                    Render();
                    return;
                }
                if (app.Page == 0 && y >= app.HomeCatY && y < app.HomeCatY + app.HomeCatH)
                {
                    int cw = UI.W / App.HomeCatNames.Length;
                    int ci = x / cw;
                    if (ci < 0) ci = 0;
                    if (ci >= App.HomeCatNames.Length) ci = App.HomeCatNames.Length - 1;
                    if (ci != app.HomeCat)
                    {
                        app.HomeCat = ci;
                        SwitchHomeCat();
                    }
                    return;
                }
                if (y < th + tbh + fh) return;

                // 列表区：按下先不动作 —— 等抬起时再判断是"点"还是"划"
                if (y >= app.ListTop)
                {
                    pressedList = true;
                    pressedBar = (x >= app.ListW);
                    pressX = x;
                    pressY = y;
                    dragStart = app.ScrollPx;
                    dragging = false;
                    if (pressedBar) { DragBarTo(y); Render(); }
                }
                return;
            }

            if (app.Page == 3)
            {
                PlayerTap(x, y);
                return;
            }

            if (app.Page == 15)  // 我的主页
            {
                for (int i = 0; i < app.ProfCount; i++)
                {
                    int ry = app.ProfRowY[i];
                    if (ry < 0 || y < ry || y >= ry + UI.S(30)) continue;
                    if (i == 0) OpenFavorites();
                    else if (i == 1) OpenHistory();
                    else OpenDownloads();
                    return;
                }
                return;
            }

            if (app.Page == 14)  // 登录页
            {
                bool hitBtn = app.QrBitmap == null
                    && x >= app.LoginBtnX && x < app.LoginBtnX + app.LoginBtnW
                    && y >= app.LoginBtnY && y < app.LoginBtnY + app.LoginBtnH;
                if (hitBtn || app.QrBitmap != null)
                {
                    qrKey = null;
                    GenerateQr();
                }
                return;
            }

            if (app.Page == 6)   // 我的
            {
                for (int i = 0; i < app.MineCount; i++)
                {
                    int ry = app.MineRowY[i];
                    if (ry < 0 || y < ry || y >= ry + UI.S(30)) continue;
                    Log("我的点击 " + i + " 登录态=" + Settings.SignedIn);
                    if (i == 0) { if (Settings.SignedIn) OpenProfile(); else OpenLogin(); }
                    else if (i == 1) OpenHistory();
                    else if (i == 2) RequireLoginPage("稍后再看");
                    else if (i == 3) OpenFavorites();
                    else if (i == 4) RequireLoginPage("追番");
                    else if (i == 5) RequireLoginPage("追剧");
                    else if (i == 6) RequireLoginPage("关注的人");
                    else if (i == 7) RequireLoginPage("粉丝");
                    else if (i == 8) OpenDownloads();
                    else if (i == 9) Navigate(2);
                    else Navigate(12);
                    return;
                }
                return;
            }

            if (app.Page == 10 && y >= app.HistTabY && y < app.HistTabY + app.HistTabH)
            {
                if (x >= app.HistTabX && x < app.HistTabX + app.HistTabW) { SwitchHistory(false); return; }
                if (x >= app.HistTab2X && x < app.HistTab2X + app.HistTabW) { SwitchHistory(true); return; }
            }
            if (app.Page == 7 && app.ExtraShowSort
                && x >= app.WriteBtnX && x < app.WriteBtnX + app.WriteBtnW
                && y >= app.WriteBtnY && y < app.WriteBtnY + app.WriteBtnH)
            {
                StartReply(null);
                return;
            }
            if (app.Page == 10 && y >= app.HistTabY && y < app.HistTabY + app.HistTabH)
            {
                if (x >= app.HistTabX && x < app.HistTabX + app.HistTabW) { SwitchHistory(false); return; }
                if (x >= app.HistTab2X && x < app.HistTab2X + app.HistTabW) { SwitchHistory(true); return; }
            }
            if (app.Page == 7 && app.ExtraShowSort
                && x >= app.SortBtnX && x < app.SortBtnX + app.SortBtnW
                && y >= app.SortBtnY && y < app.SortBtnY + app.SortBtnH)
            {
                cmtSort = cmtSort == 2 ? 0 : 2;
                app.ExtraSortText = cmtSort == 2 ? "热度" : "时间";
                cmtItems.Clear();
                cmtNextPage = 1; cmtHasMore = true; cmtLoading = false;
                cmtGen++;                      // 丢弃正在飞的旧请求
                pinnedCmt = null;
                app.ExtraScroll = 0;
                app.ExtraRows = new string[0];
                app.ExtraSubs = new string[0];
                app.Comments = new ArrayList();     // 清掉旧列表，才会显示转圈
                app.ExtraLoading = true;
                Log("评论排序切换为 " + (cmtSort == 2 ? "热度" : "时间"));
                Render();
                LoadComments(1);
                return;
            }

            if (app.Page == 7)
            {
                // 菜单已打开：先判菜单按钮
                if (app.CmtMenu)
                {
                    for (int mk = 0; mk < app.CmtMenuItems.Length && mk < 8; mk++)
                    {
                        if (x < app.CmtMenuX[mk] || x >= app.CmtMenuX[mk] + app.CmtMenuW) continue;
                        if (y < app.CmtMenuY[mk] || y >= app.CmtMenuY[mk] + app.CmtMenuH) continue;
                        app.CmtMenu = false;
                        DoCommentAction(mk);
                        Render();
                        return;
                    }
                    app.CmtMenu = false;
                    Render();
                    return;
                }
            }

            if ((app.Page >= 7 && app.Page <= 11) || app.Page == 13 || app.Page == 18 || app.Page == 19)
            {
                if (x >= app.ListW) { exBarDrag = true; exPressY = y; exDragStart = app.ExtraScroll; return; }
                exPressed = true;
                exDragging = false;
                exPressY = y;
                exDragStart = app.ExtraScroll;
                return;
            }

            if (app.Page == 15)          // 个人主页：页签切换
            {
                if (y >= app.ProfTabY && y < app.ProfTabY + app.ProfTabH)
                {
                    int tw = UI.W / App.ProfTabNames.Length;
                    int t = x / tw;
                    if (t < 0) t = 0;
                    if (t >= App.ProfTabNames.Length) t = App.ProfTabNames.Length - 1;
                    if (t != app.ProfTab) { app.ProfTab = t; LoadProfileTab(); }
                }
                return;
            }

            if (app.Page >= 2)
            {
                SettingsTap(y);
                return;
            }

            if (app.Page == 1)
            {
                // 顶部页签
                if (y < th + tbh)
                {
                    int n = app.DetailTabs.Length;
                    int idx = (x - UI.S(1)) / ((UI.W - UI.S(2)) / n);
                    if (idx == 0) { GoBack(); }
                    else if (idx == 1) ResolvePlayUrl();
                    else if (idx == 2) OpenRelated();
                    else if (idx == 3) OpenSpace();
                    return;
                }
                // 底部功能条
                if (app.ActH > 0 && y >= app.ActY && y < app.ActY + app.ActH)
                {
                    int bi = x / app.ActW;
                    Log("详情功能 " + bi);
                    if (bi == 0) DoLikeVideo();
                    else if (bi == 1) OpenCoinPicker();
                    else if (bi == 2) OpenFavPicker();
                    else if (bi == 3) ShareLink();
                    else if (bi == 4) OpenComments();
                    return;
                }
                // 内容区：开始拖动（抬起时再判定点击/长按）
                detPressed = true;
                detDragging = false;
                detPressY = y;
                detScrollStart = app.DetailScroll;
                pressAt = Environment.TickCount;
                return;
            }
        }

        // ==================== 导航栈 ====================

        static int pressAt;              // 长按计时

        /// <summary>把当前页面的临时状态（选中行/滚动）写回栈顶。</summary>
        void SaveCurrentState()
        {
            NavState s = Nav.Top;
            if (s == null) return;
            s.Sel = app.Sel;
            s.Scroll = app.ScrollPx;
            if (s.Kind == 0) s.Items = homeItems;
            else if (s.Kind == 4) s.Items = app.Items;
            else if (s.Kind == 7) s.Scroll = app.ExtraScroll;
        }

        /// <summary>按状态恢复界面。</summary>
        void ApplyState(NavState s)
        {
            if (s == null) return;
            app.Page = s.Kind;
            app.Keyword = s.Arg ?? "";
            app.SearchType = s.SearchType;
            app.ExtraTitle = s.Title ?? "";
            app.ExtraRows = s.Rows ?? new string[0];
            app.ExtraSubs = s.Subs ?? new string[0];
            app.ExtraDeletable = s.Deletable;
            if (s.Kind != 7 && s.Kind != 18) app.ExtraLoading = false;
            app.LoadError = null;
            app.Loading = false;
            app.ExtraShowSort = (s.Kind == 7 && (s.CmtRootValue == null || s.CmtRootValue.Length == 0));
            if (s.Kind == 7)
            {
                app.Comments = s.CommentList ?? new ArrayList();
                cmtRoot = s.CmtRootValue;
                if (s.CmtSortValue != 0) cmtSort = s.CmtSortValue;
                app.RootComment = s.RootCmt as CommentItem;
                app.ExtraScroll = s.Scroll;
                app.CmtMenu = false;
                app.ExtraDeletable = false;
            }

            if (s.Kind == 0)
            {
                if (s.Items != null) app.SetItems(s.Items);
                app.Sel = s.Sel;
                app.ScrollPx = s.Scroll;
                app.CanLoadMore = true;
            }
            else if (s.Kind == 1)
            {
                dTitle = s.Title2; dMeta = s.Meta; dDesc = s.Desc;
                dBvid = s.Bvid; dAid = s.Aid.ToString();
                dUpName = s.UpName; dUpMid = s.UpMid;
                app.PubDate = s.PubDateValue ?? "";
                app.DetailScroll = 0;
                app.ApplyDetail(s.Title2, s.Meta, s.Desc, s.Parts, null);
            }
            else if (s.Kind == 4)
            {
                app.SetItems(s.Items ?? new string[0][]);
                app.Sel = s.Sel;
                app.ScrollPx = s.Scroll;
            }
        }

        /// <summary>进新页面。</summary>
        NavState Navigate(int kind)
        {
            SaveCurrentState();
            NavState s = Nav.Push(kind);
            app.Sel = -1;
            app.ScrollPx = 0;
            ApplyState(s);
            Render();
            return s;
        }

        /// <summary>返回上一页。</summary>
        void GoBack()
        {
            HideReplyBox();
            SaveCurrentState();
            if (Nav.CanGoBack) Nav.Pop();
            ApplyState(Nav.Top);
            Render();
        }

        // ==================== 我的 / 关于 ====================

        void OpenMine()
        {
            Navigate(6);
        }

        /// <summary>需要登录的页面：没登录就引导去扫码。</summary>
        void RequireLoginPage(string what)
        {
            if (Settings.SignedIn)
            {
                app.Say(what + " 还没接", 2);
                Render();
                return;
            }
            app.Say(what + "需要先登录", 2);
            Render();
            OpenLogin();
        }

        void OpenFavorites()
        {
            NavState s = Navigate(13);
            s.Title = "我的收藏";
            app.ExtraTitle = s.Title;
            app.ExtraRows = new string[0];
            app.ExtraSubs = new string[0];
            app.ExtraDeletable = false;
            app.ExtraShowSort = false;
            app.ExtraLoading = true;
            Render();
            LoadFavFolders();
        }

        void LoadFavFolders()
        {
            long mid = 0;
            try { mid = long.Parse(Session.Get("DedeUserID") ?? "0"); } catch { }
            if (mid <= 0) { app.Say("需要先登录", 2); OpenLogin(); return; }
            System.Threading.Thread th = new System.Threading.Thread(delegate ()
            {
                try
                {
                    int st; string err;
                    string body = Bili.FavFolders(mid, out st, out err);
                    if (body == null) { SetExErr(13, err ?? "加载失败"); SetExReady(13, true); return; }
                    object root = Json.Parse(body);
                    ArrayList list = Json.A(root, "data.list");
                    if (list == null) { SetExRows(13, new string[0]); SetExSubs(13, new string[0]); SetExReady(13, true); return; }
                    string[] rows = new string[list.Count];
                    string[] subs = new string[list.Count];
                    favIds = new string[list.Count];
                    for (int i = 0; i < list.Count; i++)
                    {
                        Hashtable it = list[i] as Hashtable;
                        if (it == null) continue;
                        rows[i] = Json.S(it, "title") ?? "?";
                        subs[i] = Json.L(it, "media_count") + " 个视频";
                        favIds[i] = Json.L(it, "id").ToString();
                    }
                    SetExRows(13, rows); SetExSubs(13, subs); SetExErr(13, null); SetExReady(13, true);
                    Log("收藏夹 " + rows.Length + " 个");
                }
                catch (Exception e) { SetExErr(13, e.GetType().Name); SetExReady(13, true); }
            });
            th.IsBackground = true;
            th.Start();
        }

        static string[] favIds;

        /// <summary>打开某个收藏夹。</summary>
        void OpenFavFolder(string mediaId, string title)
        {
            NavState s = Navigate(19);
            s.Title = title ?? "收藏夹";
            app.ExtraTitle = s.Title;
            app.ExtraRows = new string[0];
            app.ExtraSubs = new string[0];
            app.ExtraDeletable = false;
            app.ExtraShowSort = false;
            app.ExtraLoading = true;
            Render();
            System.Threading.Thread th = new System.Threading.Thread(delegate ()
            {
                try
                {
                    int st; string err;
                    long mid2 = 0;
                    try { mid2 = long.Parse(mediaId); } catch { }
                    string body = Bili.FavItems(mid2, 1, out st, out err);
                    if (body == null) { SetExErr(19, err ?? "加载失败"); SetExReady(19, true); return; }
                    object root = Json.Parse(body);
                    ArrayList list = Json.A(root, "data.medias");
                    if (list == null) { SetExRows(19, new string[0]); SetExSubs(19, new string[0]); SetExReady(19, true); return; }
                    ArrayList rows = new ArrayList(), subs = new ArrayList(), ids = new ArrayList();
                    for (int i = 0; i < list.Count; i++)
                    {
                        Hashtable it = list[i] as Hashtable;
                        if (it == null) continue;
                        string bv = Json.S(it, "bvid") ?? "";
                        string ti = Json.S(it, "title");
                        Hashtable up = Json.Get(it, "upper") as Hashtable;
                        string upName = up == null ? "?" : Json.S(up, "name");
                        bool invalid = (bv.Length == 0) || (ti == null) || ti.IndexOf("已失效") >= 0;
                        if (ti == null || ti.Length == 0) ti = "已失效视频";
                        rows.Add(ti);
                        subs.Add(invalid ? "已失效" : ("UP:" + upName));
                        ids.Add(bv);
                    }
                    SetExRows(19, (string[])rows.ToArray(typeof(string)));
                    SetExSubs(19, (string[])subs.ToArray(typeof(string)));
                    SetExIds(19, (string[])ids.ToArray(typeof(string)));
                    SetExErr(19, null); SetExReady(19, true);
                    Log("收藏夹内容 " + rows.Count + " 条");
                }
                catch (Exception e) { SetExErr(19, e.GetType().Name); SetExReady(19, true); }
            });
            th.IsBackground = true;
            th.Start();
        }

        // ==================== 二维码登录 ====================

        static string qrKey;
        static int qrPollAt;
        static bool qrPolling;
        static volatile bool qrDone, loginDone;
        static volatile string qrUrl, qrErr, qrStatus;
        static volatile bool profReady;
        static volatile string profName, profMid, profLevel;

        /// <summary>把文本编成二维码位图（白底黑块 + 静区）。</summary>
        static System.Drawing.Bitmap BuildQrBitmap(string text)
        {
            try
            {
                bool[][] m = QrCode.Encode(text);
                int n = m.Length;
                int scale = UI.S(3);
                if (n * scale + UI.S(8) > UI.W - UI.S(20)) scale = Math.Max(2, (UI.W - UI.S(28)) / n);
                int quiet = 2;
                int px = (n + quiet * 2) * scale;
                System.Drawing.Bitmap bmp = new System.Drawing.Bitmap(px, px);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.White);
                    SolidBrush black = new SolidBrush(Color.Black);
                    for (int y = 0; y < n; y++)
                        for (int x = 0; x < n; x++)
                            if (m[y][x])
                                g.FillRectangle(black, (x + quiet) * scale, (y + quiet) * scale, scale, scale);
                    black.Dispose();
                }
                Log("二维码位图 " + px + "px 模块数 " + n);
                return bmp;
            }
            catch (Exception e) { Log("二维码生成失败 " + e.GetType().Name + " " + e.Message); return null; }
        }

        void OpenLogin()
        {
            Navigate(14);
            app.QrBitmap = null;
            app.LoginStatus = "请点击按钮，生成二维码并登录";
            Render();
        }

        void GenerateQr()
        {
            app.LoginStatus = "正在生成二维码…";
            Render();
            System.Threading.Thread th = new System.Threading.Thread(delegate ()
            {
                try
                {
                    int st; string err;
                    string body = Bili.Passport("/x/passport-login/web/qrcode/generate", out st, out err);
                    if (body == null) { qrErr = err ?? "网络失败"; qrDone = true; return; }
                    object root = Json.Parse(body);
                    qrUrl = Json.S(root, "data.url");
                    qrKey = Json.S(root, "data.qrcode_key");
                    if (qrUrl == null || qrKey == null)
                    {
                        qrErr = "接口无二维码 code=" + Json.I(root, "code") + " " + (Json.S(root, "message") ?? "");
                        Log("二维码接口原文: " + body.Substring(0, Math.Min(200, body.Length)));
                        qrDone = true;
                        return;
                    }
                    qrErr = null;
                    qrDone = true;
                    Log("二维码已生成 key=" + qrKey.Substring(0, Math.Min(8, qrKey.Length)));
                }
                catch (Exception e) { qrErr = e.GetType().Name; qrDone = true; }
            });
            th.IsBackground = true;
            th.Start();
        }

        void PollQr()
        {
            if (qrKey == null) return;
            qrPolling = true;
            string key = qrKey;
            System.Threading.Thread th = new System.Threading.Thread(delegate ()
            {
                try
                {
                    int st; string err;
                    string body = Bili.Passport("/x/passport-login/web/qrcode/poll?qrcode_key=" + key, out st, out err);
                    if (body != null)
                    {
                        object root = Json.Parse(body);
                        int code = Json.I(root, "data.code");
                        if (code == 0) { SaveLoginCookies(); loginDone = true; qrStatus = "登录成功"; qrKey = null; }
                        else if (code == 86090) qrStatus = "已扫码，请在手机上确认";
                        else if (code == 86038) { qrStatus = "二维码已失效，请重新生成"; qrKey = null; }
                        else qrStatus = "等待扫码…";
                    }
                }
                catch { }
                finally { qrPolling = false; }
            });
            th.IsBackground = true;
            th.Start();
        }

        void SaveLoginCookies()
        {
            try
            {
                System.Collections.ArrayList sc = TlsHttp.LastSetCookies;
                for (int i = 0; sc != null && i < sc.Count; i++)
                {
                    string line = (string)sc[i];
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string name = line.Substring(0, eq).Trim();
                    string rest = line.Substring(eq + 1);
                    int semi = rest.IndexOf(';');
                    string val = semi >= 0 ? rest.Substring(0, semi) : rest;
                    if (name == "SESSDATA" || name == "bili_jct" || name == "DedeUserID")
                        Session.Set(name, val.Trim());
                    if (name == "DedeUserID__ckMd5") Session.Set("uid_md5", val.Trim());
                }
                Log("登录票据已保存: SESSDATA=" + (Session.Get("SESSDATA") != null ? "有" : "无")
                    + " bili_jct=" + (Session.Get("bili_jct") != null ? "有" : "无"));
            }
            catch (Exception e) { Log("保存登录票据失败 " + e.GetType().Name); }
        }

        void RefreshProfile()
        {
            System.Threading.Thread th = new System.Threading.Thread(delegate ()
            {
                try
                {
                    int st; string err;
                    string body = Bili.Nav(out st, out err);
                    if (body == null) { profReady = true; return; }
                    object root = Json.Parse(body);
                    Hashtable d = Json.Get(root, "data") as Hashtable;
                    if (d == null) { profReady = true; return; }
                    profName = Json.S(d, "uname");
                    profMid = Json.L(d, "mid").ToString();
                    Hashtable lv = Json.Get(d, "level_info") as Hashtable;
                    int l = lv == null ? 0 : Json.I(lv, "current_level");
                    profLevel = "LV" + l + "   硬币 " + Json.L(d, "money");
                    if (profName != null) Session.Set("uname", profName);
                    profReady = true;
                    Log("资料 " + profName + " UID " + profMid);
                }
                catch { profReady = true; }
            });
            th.IsBackground = true;
            th.Start();
        }

        void Logout()
        {
            Session.Remove("SESSDATA");
            Session.Remove("bili_jct");
            Session.Remove("DedeUserID");
            Session.Remove("uname");
            profName = null; profMid = null; profLevel = null;
            app.ProfName = ""; app.ProfMid = ""; app.ProfLevel = "";
            app.Say("已退出登录", 3);
            Log("已退出登录，票据已清除");
            Render();
        }

        void OpenProfile()
        {
            NavState pn = Navigate(15);
            pn.Title = "我的主页";
            app.ProfName = profName ?? "";
            app.ProfMid = profMid ?? "";
            app.ProfLevel = profLevel ?? "";
            RefreshProfile();
        }

        // ==================== 列表页 ====================


        void OpenHistory()
        {
            NavState s = Navigate(10);
            s.Title = "观看历史";
            s.Rows = History.Titles();
            s.Subs = History.Ids();
            s.Ids = History.Ids();
            s.Deletable = true;
            app.ExtraTitle = s.Title;
            app.ExtraRows = s.Rows;
            app.ExtraSubs = s.Subs;
            localRows = s.Rows;
            localSubs = s.Subs;
            localIds = History.Ids();
            SetExIds(10, localIds);
            app.ExtraDeletable = false;
            app.HistOnline = true;           // 默认显示在线历史
            Render();
            if (histRows.Count == 0) LoadOnlineHistory();
            else ApplyHistoryData(true);
        }

        static string[] localRows = new string[0], localSubs = new string[0], localIds = new string[0];

        /// <summary>切换本地/在线：用缓存，不重新请求。</summary>
        void SwitchHistory(bool online)
        {
            if (app.HistOnline == online) return;
            app.HistOnline = online;
            if (online)
            {
                if (histRows.Count == 0) { LoadOnlineHistory(); return; }
                ApplyHistoryData(true);
            }
            else ApplyHistoryData(false);
        }

        void ApplyHistoryData(bool online)
        {
            if (online)
            {
                app.ExtraRows = (string[])histRows.ToArray(typeof(string));
                app.ExtraSubs = (string[])histSubs.ToArray(typeof(string));
                SetExIds(10, (string[])histIds.ToArray(typeof(string)));
                app.ExtraDeletable = false;
            }
            else
            {
                app.ExtraRows = localRows;
                app.ExtraSubs = localSubs;
                SetExIds(10, localIds);
                app.ExtraDeletable = true;
            }
            app.ExtraScroll = 0;
            Render();
        }

        static long histMax, histViewAt;
        static volatile bool histHasMore = true, histLoading;
        static readonly ArrayList histRows = new ArrayList();
        static readonly ArrayList histSubs = new ArrayList();
        static readonly ArrayList histIds = new ArrayList();

        /// <summary>在线观看历史（云端记录），按 cursor 往下翻页。</summary>
        void LoadOnlineHistory()
        {
            LoadOnlineHistoryAt(false);
        }

        void LoadOnlineHistoryAt(bool append)
        {
            if (histLoading) return;
            histLoading = true;
            if (!append)
            {
                histMax = 0; histViewAt = 0; histHasMore = true;
                histRows.Clear(); histSubs.Clear(); histIds.Clear();
                app.ExtraLoading = true;
                app.ExtraRows = new string[0];
                app.ExtraSubs = new string[0];
            }
            Render();
            long useMax = histMax, useView = histViewAt;
            System.Threading.Thread th = new System.Threading.Thread(delegate ()
            {
                try
                {
                    int st; string err;
                    string body = Bili.HistoryCursor(useMax, useView, out st, out err);
                    if (body == null) { SetExErr(10, err ?? "加载失败"); SetExReady(10, true); return; }
                    object root = Json.Parse(body);
                    ArrayList list = Json.A(root, "data.list");
                    if (list == null) { SetExRows(10, new string[0]); SetExSubs(10, new string[0]); SetExReady(10, true); return; }
                    ArrayList rows = new ArrayList(), subs = new ArrayList(), ids = new ArrayList();
                    for (int i = 0; i < list.Count; i++)
                    {
                        Hashtable it = list[i] as Hashtable;
                        if (it == null) continue;
                        Hashtable h = Json.Get(it, "history") as Hashtable;
                        string bv = h == null ? null : Json.S(h, "bvid");
                        string ti = Json.S(it, "title");
                        if (ti == null) ti = "?";
                        string au = Json.S(it, "author_name");
                        long va = Json.L(it, "view_at");
                        string when = "";
                        try
                        {
                            long secs = va - (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds;
                            long ago = -secs;
                            when = ago < 3600 ? (ago / 60) + " 分钟前"
                                 : ago < 86400 ? (ago / 3600) + " 小时前"
                                 : (ago / 86400) + " 天前";
                        }
                        catch { }
                        rows.Add(ti);
                        subs.Add((au ?? "?") + "　" + when);
                        ids.Add(bv ?? "");
                    }
                    for (int i = 0; i < rows.Count; i++)
                    {
                        histRows.Add(rows[i]); histSubs.Add(subs[i]); histIds.Add(ids[i]);
                    }
                    // cursor：拿下一页的位置
                    Hashtable cur = Json.Get(root, "data.cursor") as Hashtable;
                    if (cur != null)
                    {
                        histMax = Json.L(cur, "max");
                        histViewAt = Json.L(cur, "view_at");
                    }
                    if (rows.Count == 0 || (cur == null)) histHasMore = false;
                    SetExRows(10, (string[])histRows.ToArray(typeof(string)));
                    SetExSubs(10, (string[])histSubs.ToArray(typeof(string)));
                    SetExIds(10, (string[])histIds.ToArray(typeof(string)));
                    SetExReady(10, true);
                    Log("在线历史 +" + rows.Count + " 条，累计 " + histRows.Count);
                }
                catch (Exception e) { SetExErr(10, e.GetType().Name); SetExReady(10, true); }
                finally { histLoading = false; }
            });
            th.IsBackground = true;
            th.Start();
        }

        void OpenDownloads()
        {
            ArrayList names = new ArrayList(), subs = new ArrayList();
            try
            {
                string dir = AppDir() + "\\data\\cache";
                if (System.IO.Directory.Exists(dir))
                {
                    string[] fs = System.IO.Directory.GetFiles(dir, "*.mp4");
                    for (int i = 0; i < fs.Length; i++)
                    {
                        long len = new System.IO.FileInfo(fs[i]).Length;
                        names.Add(System.IO.Path.GetFileNameWithoutExtension(fs[i]));
                        subs.Add((len / 1024 / 1024) + " MB");
                    }
                }
            }
            catch { }
            NavState s = Navigate(11);
            s.Title = "我的下载";
            s.Rows = (string[])names.ToArray(typeof(string));
            s.Subs = (string[])subs.ToArray(typeof(string));
            app.ExtraTitle = s.Title;
            app.ExtraRows = s.Rows;
            app.ExtraSubs = s.Subs;
            app.ExtraDeletable = false;
            Render();
        }

        // ==================== 评论 ====================

        static readonly ArrayList cmtItems = new ArrayList();
        static int cmtNextPage = 1;
        static volatile bool cmtLoading, cmtReady, cmtHasMore = true;
        static volatile string cmtErr;
        static int cmtGen;
        static int cmtSort = 2;          // 2=热度 0=时间
        static string cmtRoot;           // 非空=正在看楼中楼
        static int cmtTotal;
        static bool ipLogged;
        static CommentItem replyTarget;
        static string replyRoot, replyParent, replyAfterRpid;
        static volatile bool likeDone, likeOK;
        static volatile string likeMsg;
        static volatile bool reloadAfterPost;
        static string lastPostedText;
        static CommentItem pinnedCmt;
        static string lastPostedRpid;      // 自己刚发的评论，先钉在最前面
        System.Windows.Forms.TextBox replyBox;

        // ==================== 三连（照 Android InteractionApi / FavoriteApi） ====================

        static volatile bool actDone, actOK;
        static volatile string actMsg;

        void NeedLogin()
        {
            app.Say("需要先登录", 2);
            Render();
            OpenLogin();
        }

        void DoLikeVideo()
        {
            if (!Settings.SignedIn) { NeedLogin(); return; }
            bool like = !app.DLiked;
            string aid = dAid;
            app.Say(like ? "正在点赞…" : "正在取消…", 1.5);
            Render();
            System.Threading.Thread th = new System.Threading.Thread(delegate ()
            {
                try
                {
                    int st; string err;
                    string body = Bili.ArchiveLike(aid, like, out st, out err);
                    if (body == null) { actMsg = "失败：" + err; actOK = false; actDone = true; return; }
                    int code = Json.I(Json.Parse(body), "code");
                    actOK = code == 0;
                    actMsg = actOK ? (like ? "已点赞" : "已取消点赞") : ("失败 code=" + code);
                    if (actOK) app.DLiked = like;
                    actDone = true;
                }
                catch (Exception e) { actMsg = e.GetType().Name; actDone = true; }
            });
            th.IsBackground = true;
            th.Start();
        }

        static volatile bool coinBalReady;
        static long coinBalValue = -1;

        void OpenCoinPicker()
        {
            if (!Settings.SignedIn) { NeedLogin(); return; }
            app.CoinPicker = true;
            app.CoinBalance = -1;
            Render();
            System.Threading.Thread th = new System.Threading.Thread(delegate ()
            {
                try { coinBalValue = Bili.CoinBalance(); }
                catch { coinBalValue = -1; }
                coinBalReady = true;
            });
            th.IsBackground = true;
            th.Start();
        }

        void CoinVideo(int count)
        {
            if (!Settings.SignedIn) { NeedLogin(); return; }
            string aid = dAid;
            app.Say(count == 1 ? "正在投 1 枚…" : "正在投 2 枚…", 1.5);
            Render();
            System.Threading.Thread th = new System.Threading.Thread(delegate ()
            {
                try
                {
                    int st; string err;
                    string body = Bili.ArchiveCoin(aid, count, out st, out err);
                    if (body == null) { actMsg = "失败：" + err; actOK = false; actDone = true; return; }
                    object root = Json.Parse(body);
                    int code = Json.I(root, "code");
                    actOK = code == 0;
                    actMsg = actOK ? ("已投 " + count + " 枚硬币")
                                   : ("失败 code=" + code + " " + (Json.S(root, "message") ?? ""));
                    actDone = true;
                }
                catch (Exception e) { actMsg = e.GetType().Name; actDone = true; }
            });
            th.IsBackground = true;
            th.Start();
        }

        /// <summary>打开收藏夹选择框（勾选状态来自 favoured 接口）。</summary>
        void OpenFavPicker()
        {
            if (!Settings.SignedIn) { NeedLogin(); return; }
            app.FavPicker = true;
            app.FavLoading = true;
            app.FavNames = new string[0];
            app.FavChecked = new bool[0];
            app.FavCount = -1;
            Render();
            string aid = dAid;
            System.Threading.Thread th = new System.Threading.Thread(delegate ()
            {
                try
                {
                    long mid = 0;
                    try { mid = long.Parse(Session.Get("DedeUserID") ?? "0"); } catch { }
                    int st; string err;
                    string fb = Bili.FavFolders(mid, aid, out st, out err);
                    if (fb == null) { actMsg = "读取收藏夹失败：" + err; actDone = true; return; }
                    ArrayList fl = Json.A(Json.Parse(fb), "data.list");
                    if (fl == null || fl.Count == 0) { actMsg = "没有收藏夹"; actDone = true; return; }

                    System.Collections.ArrayList names = new System.Collections.ArrayList();
                    System.Collections.ArrayList ids = new System.Collections.ArrayList();
                    for (int i = 0; i < fl.Count; i++)
                    {
                        Hashtable f = fl[i] as Hashtable;
                        if (f == null) continue;
                        names.Add(Json.S(f, "title") ?? "?");
                        ids.Add(Json.L(f, "id").ToString());
                    }
                    if (fl.Count > 0 && fl[0] is Hashtable)
                    {
                        System.Text.StringBuilder kb2 = new System.Text.StringBuilder();
                        foreach (DictionaryEntry de in (Hashtable)fl[0])
                            kb2.Append(de.Key).Append("=").Append(de.Value).Append("  ");
                        Log("收藏夹项字段: " + kb2.ToString());
                    }
                    // 已收藏到哪些夹子
                    System.Collections.ArrayList checkedIds = new System.Collections.ArrayList();
                    // 不做"是否已收藏"检测：列表全部从空勾开始，
                    // 用户点一下=选中（完成时加入），再点一下=取消。
                    // 这样零额外请求，低配设备也不会卡。
                    favPickerNames = (string[])names.ToArray(typeof(string));
                    favPickerIds = (string[])ids.ToArray(typeof(string));
                    favPickerCount = -1;
                    bool[] ck = new bool[favPickerIds.Length];
                    favPickerChecked = ck;
                    favPickerOrig = (bool[])ck.Clone();
                    app.FavScroll = 0;
                    favPickerReady = true;
                    Log("收藏夹选择框 " + ck.Length + " 个，已收藏 " + checkedIds.Count);
                }
                catch (Exception e) { actMsg = e.GetType().Name; actDone = true; }
            });
            th.IsBackground = true;
            th.Start();
        }

        static volatile bool favPickerReady;
        static int favPickerCount = -1;
        static string[] favPickerNames, favPickerIds;
        static bool[] favPickerChecked;

        /// <summary>收藏夹选择框里点某一行：切换这个夹子的收藏状态。</summary>
        void ToggleFav(int idx)
        {
            if (favPickerIds == null || idx < 0 || idx >= favPickerIds.Length) return;
            string aid = dAid;
            string fid = favPickerIds[idx];
            bool add = !favPickerChecked[idx];
            app.Say(add ? "正在收藏…" : "正在取消…", 1.5);
            Render();
            System.Threading.Thread th = new System.Threading.Thread(delegate ()
            {
                try
                {
                    int st; string err;
                    string body = Bili.FavDeal(aid, fid, add, out st, out err);
                    if (body == null) { actMsg = "失败：" + err; actDone = true; return; }
                    object root = Json.Parse(body);
                    int code = Json.I(root, "code");
                    if (code == 0)
                    {
                        favPickerChecked[idx] = add;
                        app.DFaved = add;
                        favPickerRedraw = true;
                    }
                    else if (code == -204 && add == false)
                    {
                        favPickerChecked[idx] = false;
                        favPickerRedraw = true;
                    }
                    else if (code == -204)
                    {
                        // 已经在里面了：标上勾，提示再点一次可取消
                        favPickerChecked[idx] = true;
                        favPickerRedraw = true;
                        actMsg = "已在该收藏夹中（再点一次可取消）";
                        actDone = true;
                    }
                    else actMsg = "失败 code=" + code + " " + (Json.S(root, "message") ?? "");
                    actDone = code != 0;
                }
                catch (Exception e) { actMsg = e.GetType().Name; actDone = true; }
            });
            th.IsBackground = true;
            th.Start();
        }

        static volatile bool favPickerRedraw;
        static bool[] favPickerOrig;         // 打开时的状态，用来算差异
        static bool favDragged;              // 选择框里拖动过就不算点击
        static int favPressY, favDragStart;
        static bool favBarDrag;

        /// <summary>把屏幕 y 映射成选择框滚动位置。</summary>
        void ScrollFavTo(int y)
        {
            if (app.FavMaxScroll <= 0) return;
            int track = app.FavListH - UI.S(16);
            if (track <= 0) return;
            int rel = y - app.FavListTop - UI.S(8);
            app.FavScroll = (int)((long)rel * app.FavMaxScroll / track);
            if (app.FavScroll < 0) app.FavScroll = 0;
            if (app.FavScroll > app.FavMaxScroll) app.FavScroll = app.FavMaxScroll;
            Render();
        }

        /// <summary>收藏夹选择框里抬起：判定点击 / 拖动。</summary>
        void FavPickerUp(int x, int y)
        {
            if (favDragged) { favDragged = false; return; }
            // 完成按钮
            if (x >= app.FavCloseX && x < app.FavCloseX + app.FavCloseW
                && y >= app.FavCloseY && y < app.FavCloseY + app.FavCloseH)
            {
                ApplyFavChanges();
                return;
            }
            // 点框外 = 完成
            if (x < app.FavPanelX || x > app.FavPanelX + app.FavPanelW
                || y < app.FavPanelY || y > app.FavPanelY + app.FavPanelH)
            {
                ApplyFavChanges();
                return;
            }
            // 列表区：切换勾选（不提交）
            if (y >= app.FavListTop && y < app.FavListTop + app.FavListH)
            {
                int idx = (y - app.FavListTop + app.FavScroll) / app.FavRowH2;
                if (idx >= 0 && idx < favPickerChecked.Length)
                {
                    favPickerChecked[idx] = !favPickerChecked[idx];
                    app.FavChecked = favPickerChecked;
                    Render();
                }
            }
        }

        /// <summary>点"完成"：只把变化的夹子提交给服务器。</summary>
        void ApplyFavChanges()
        {
            app.FavPicker = false;
            Render();
            if (favPickerIds == null || favPickerOrig == null) return;
            ArrayList addIds = new ArrayList(), delIds = new ArrayList();
            for (int i = 0; i < favPickerIds.Length && i < favPickerChecked.Length; i++)
            {
                bool now = favPickerChecked[i];
                bool was = i < favPickerOrig.Length && favPickerOrig[i];
                if (now == was) continue;
                if (now) addIds.Add(favPickerIds[i]); else delIds.Add(favPickerIds[i]);
            }
            if (addIds.Count == 0 && delIds.Count == 0) { app.Say("没有改动", 2); Render(); return; }
            string aid = dAid;
            app.Say("正在保存收藏…", 2);
            Render();
            System.Threading.Thread th = new System.Threading.Thread(delegate ()
            {
                try
                {
                    int ok = 0, fail = 0;
                    int st; string err;
                    for (int i = 0; i < addIds.Count; i++)
                    {
                        string body = Bili.FavDeal(aid, (string)addIds[i], true, out st, out err);
                        int code = body == null ? -1 : Json.I(Json.Parse(body), "code");
                        if (code == 0) ok++; else fail++;
                    }
                    for (int i = 0; i < delIds.Count; i++)
                    {
                        string body = Bili.FavDeal(aid, (string)delIds[i], false, out st, out err);
                        int code = body == null ? -1 : Json.I(Json.Parse(body), "code");
                        if (code == 0) ok++; else fail++;
                    }
                    actMsg = fail == 0 ? ("已保存 " + ok + " 项")
                                       : ("保存 " + ok + " 项，失败 " + fail + " 项");
                    actOK = fail == 0;
                    actDone = true;
                }
                catch (Exception e) { actMsg = e.GetType().Name; actDone = true; }
            });
            th.IsBackground = true;
            th.Start();
        }

        /// <summary>收藏到默认（第一个）收藏夹；再点一次取消。</summary>
        void DoFavVideo()
        {
            if (!Settings.SignedIn) { NeedLogin(); return; }
            string aid = dAid;
            bool add = !app.DFaved;
            app.Say(add ? "正在收藏…" : "正在取消收藏…", 1.5);
            Render();
            System.Threading.Thread th = new System.Threading.Thread(delegate ()
            {
                try
                {
                    long mid = 0;
                    try { mid = long.Parse(Session.Get("DedeUserID") ?? "0"); } catch { }
                    int st; string err;
                    string fb = Bili.FavFolders(mid, out st, out err);
                    string folderId = null, folderName = "默认收藏夹";
                    if (fb != null)
                    {
                        object fr = Json.Parse(fb);
                        ArrayList fl = Json.A(fr, "data.list");
                        if (fl != null && fl.Count > 0)
                        {
                            Hashtable f0 = fl[0] as Hashtable;
                            folderId = Json.L(f0, "id").ToString();
                            folderName = Json.S(f0, "title") ?? folderName;
                        }
                    }
                    if (folderId == null) { actMsg = "没有可用收藏夹"; actDone = true; return; }
                    string body = Bili.FavDeal(aid, folderId, add, out st, out err);
                    if (body == null) { actMsg = "失败：" + err; actDone = true; return; }
                    object root = Json.Parse(body);
                    int code = Json.I(root, "code");
                    actOK = code == 0;
                    actMsg = actOK ? ((add ? "已收藏到 " : "已取消收藏 ") + folderName) : ("失败 code=" + code);
                    if (actOK) app.DFaved = add;
                    actDone = true;
                }
                catch (Exception e) { actMsg = e.GetType().Name; actDone = true; }
            });
            th.IsBackground = true;
            th.Start();
        }

        /// <summary>进入详情时查一次是否已点赞。</summary>
        void CheckLiked(string aid)
        {
            System.Threading.Thread th = new System.Threading.Thread(delegate ()
            {
                try
                {
                    string body = Bili.ArchiveHasLike(aid);
                    if (body == null) return;
                    object root = Json.Parse(body);
                    app.DLiked = Json.I(root, "data") == 1;
                }
                catch { }
            });
            th.IsBackground = true;
            th.Start();
        }

        void OpenComments()
        {
            if (dAid == null) { app.Say("还没有视频信息", 2); return; }
            NavState ns = Navigate(7);
            ns.Title = "评论";
            app.ExtraTitle = ns.Title;
            app.ExtraRows = new string[0];
            app.ExtraSubs = new string[0];
            app.ExtraScroll = 0;
            app.ExtraDeletable = false;
            app.ExtraShowSort = true;
            app.ExtraSortText = cmtSort == 2 ? "热度" : "时间";
            app.RootComment = null;
            app.CommentTotal = 0;
            cmtItems.Clear();
            cmtNextPage = 1; cmtHasMore = true; cmtLoading = false; cmtErr = null;
            cmtRoot = null;
            ns.CommentList = new ArrayList();
            ns.CmtRootValue = null;
            ns.CmtSortValue = cmtSort;
            app.ExtraLoading = true;
            Render();
            LoadComments(1);
        }

        void OpenSubReplies(CommentItem root)
        {
            if (root == null) return;
            NavState ns = Navigate(7);
            ns.Title = "回复";
            ns.Arg = root.Rpid;
            app.ExtraTitle = ns.Title;
            app.ExtraShowSort = false;
            app.ExtraDeletable = false;
            app.Comments = new ArrayList();
            app.ExtraScroll = 0;
            app.ExtraLoading = true;
            cmtRoot = root.Rpid;
            app.RootComment = root;
            ns.RootCmt = root;
            ns.CommentList = new ArrayList();
            ns.CmtRootValue = root.Rpid;
            cmtItems.Clear();
            Render();
            Log("楼中楼 root=" + root.Rpid);
            ReloadSubReplies();
        }

        /// <summary>重载当前楼中楼。</summary>
        void ReloadSubReplies()
        {
            if (cmtRoot == null || dAid == null) return;
            string aid = dAid, rpid = cmtRoot;
            app.ExtraLoading = true;
            Render();
            System.Threading.Thread th = new System.Threading.Thread(delegate ()
            {
                try
                {
                    int st; string err;
                    string body = Bili.Get("/x/v2/reply/reply?type=1&oid=" + aid + "&root=" + rpid
                                           + "&ps=20&pn=1", out st, out err);
                    if (body != null) ParseReplies(body, true);
                    else cmtErr = err;
                }
                catch (Exception e) { cmtErr = e.GetType().Name; }
                cmtReady = true;
            });
            th.IsBackground = true;
            th.Start();
        }

        /// <summary>解析 replies 数组，追加到 cmtItems。</summary>
        int ParseReplies(string body, bool sub)
        {
            object root = Json.Parse(body);
            int code = Json.I(root, "code");
            if (code != 0)
            {
                cmtErr = "code=" + code + " " + (Json.S(root, "message") ?? "");
                return 0;
            }
            ArrayList reps = Json.A(root, "data.replies");
            int acount = Json.I(root, "data.page.acount");
            string upMid = dUpMid.ToString();
            int added = 0;
            for (int i = 0; reps != null && i < reps.Count; i++)
            {
                Hashtable r = reps[i] as Hashtable;
                if (r == null) continue;
                CommentItem ci = new CommentItem();
                Hashtable mem = Json.Get(r, "member") as Hashtable;
                Hashtable con = Json.Get(r, "content") as Hashtable;
                Hashtable lv = mem == null ? null : (Json.Get(mem, "level_info") as Hashtable);
                Hashtable rc = Json.Get(r, "reply_control") as Hashtable;

                ci.Rpid = Json.L(r, "rpid").ToString();
                ci.Mid = mem == null ? "0" : Json.L(mem, "mid").ToString();
                ci.Uname = mem == null ? "?" : Json.S(mem, "uname");
                ci.Level = lv == null ? 0 : Json.I(lv, "current_level");
                ci.IsUp = (ci.Mid == upMid);
                string msg = con == null ? "" : (Json.S(con, "message") ?? "");
                ci.Message = msg.Replace("\r", " ").Replace("\n", " ");
                ci.LikeRaw = Json.L(r, "like");
                ci.Like = CommentFmt.View(ci.LikeRaw);
                ci.TimeText = CommentFmt.Time(Json.L(r, "ctime"));
                ci.Ip = rc == null ? "" : CommentFmt.IpFrom(Json.S(rc, "location"));
                ci.ReplyCount = sub ? 0 : Json.I(r, "rcount");
                if (!ipLogged)
                {
                    ipLogged = true;
                    System.Text.StringBuilder kb = new System.Text.StringBuilder();
                    if (rc != null)
                        foreach (DictionaryEntry de in rc) kb.Append(de.Key).Append("=").Append(de.Value).Append("  ");
                    Log("评论字段 reply_control: " + (kb.Length > 0 ? kb.ToString() : "（空）"));
                }
                cmtItems.Add(ci);
                added++;
            }
            cmtTotal = acount;
            return added;
        }

        void LoadComments(int pn)
        {
            if (cmtLoading || !cmtHasMore) return;
            cmtLoading = true;
            app.ExtraLoading = true;
            Render();
            int gen = ++cmtGen;
            string aid = dAid;
            int sort = cmtSort;
            Log("评论 加载第 " + pn + " 页");
            System.Threading.Thread th = new System.Threading.Thread(delegate ()
            {
                try
                {
                    int st; string err;
                    string body = Bili.Get("/x/v2/reply?type=1&oid=" + aid + "&ps=20&pn=" + pn
                                           + "&sort=" + sort, out st, out err);
                    if (body == null) { cmtErr = err; cmtReady = true; return; }
                    int added = ParseReplies(body, false);
                    if (gen != cmtGen) return;
                    Log("评论 第 " + pn + " 页 +" + added + " 条 总计=" + cmtItems.Count + " 总数=" + cmtTotal);
                    if (added == 0 || (cmtTotal > 0 && cmtItems.Count >= cmtTotal)) cmtHasMore = false;
                    cmtErr = null;
                    cmtReady = true;
                }
                catch (Exception e) { if (gen == cmtGen) { cmtErr = e.GetType().Name; cmtReady = true; } }
                finally { cmtLoading = false; }
            });
            th.IsBackground = true;
            th.Start();
        }

        void OpenCommentDetail(CommentItem c)
        {
            NavState ns = Navigate(18);
            ns.Title = "评论详情";
            app.CommentDetail = c;
            app.ExtraScroll = 0;
            Render();
        }

        void OpenUserSpace(CommentItem c)
        {
            long mid = 0;
            try { mid = long.Parse(c.Mid); } catch { }
            if (mid <= 0) { app.Say("拿不到用户 id", 2); Render(); return; }
            OpenSpaceByMid(mid, c.Uname);
        }

        void DoCommentAction(int k)
        {
            if (app.CmtSel < 0 || app.CmtSel >= app.Comments.Count) return;
            if (k < 0 || k >= app.CmtMenuItems.Length) return;
            CommentItem c = (CommentItem)app.Comments[app.CmtSel];
            string act = app.CmtMenuItems[k];
            if (act == "回复") { StartReply(c); return; }
            if (act == "点赞") { LikeComment(c); return; }
            if (act == "查看回复") { OpenSubReplies(c); return; }
            if (act == "查看详细评论") { OpenCommentDetail(c); return; }
            if (act == "查看Ta的主页") { OpenUserSpace(c); return; }
            if (act == "复制")
            {
                try
                {
                    System.Windows.Forms.Clipboard.SetDataObject(c.Message ?? "");
                    app.Say("评论已复制", 2);
                    Log("复制评论 " + c.Rpid);
                }
                catch { app.Say("复制失败", 2); }
                Render();
            }
        }

        void LikeComment(CommentItem c)
        {
            if (!Settings.SignedIn) { app.Say("点赞需要先登录", 2); Render(); OpenLogin(); return; }
            string aid = dAid, rpid = c.Rpid;
            int action = c.Liked ? 0 : 1;
            app.Say("正在" + (action == 1 ? "点赞" : "取消赞") + "…", 1.5);
            System.Threading.Thread th = new System.Threading.Thread(delegate ()
            {
                try
                {
                    int st; string err;
                    string body = Bili.CommentLike(aid, rpid, action, out st, out err);
                    if (body == null) { likeMsg = "失败:" + err; likeDone = true; return; }
                    object root = Json.Parse(body);
                    likeOK = Json.I(root, "code") == 0;
                    likeMsg = likeOK ? (action == 1 ? "已点赞" : "已取消") : ("失败 code=" + Json.I(root, "code"));
                    likeDone = true;
                }
                catch (Exception e) { likeMsg = e.GetType().Name; likeDone = true; }
            });
            th.IsBackground = true;
            th.Start();
        }

        void StartReply(CommentItem c)
        {
            if (!Settings.SignedIn) { app.Say("需要先登录", 2); Render(); OpenLogin(); return; }
            replyTarget = c;
            // B 站规则：回复根评论 root=parent=该评论 rpid；回复子评论 root=根 rpid, parent=子 rpid
            if (c == null) { replyRoot = null; replyParent = null; }
            else if (cmtRoot != null) { replyRoot = cmtRoot; replyParent = c.Rpid; }
            else { replyRoot = c.Rpid; replyParent = c.Rpid; }
            replyAfterRpid = c == null ? null : (cmtRoot != null ? cmtRoot : c.Rpid);
            Log("准备回复 root=" + (replyRoot ?? "null") + " parent=" + (replyParent ?? "null"));

            if (replyBox == null)
            {
                replyBox = new System.Windows.Forms.TextBox();
                replyBox.Font = UI.FList;
                replyBox.Visible = false;
                replyBox.KeyDown += delegate (object o, KeyEventArgs ke)
                {
                    if (ke.KeyCode == Keys.Enter) { ke.Handled = true; SendReply(); }
                    else if (ke.KeyCode == Keys.Escape) { HideReplyBox(); Render(); }
                };
                Controls.Add(replyBox);
            }
            replyBox.Text = "";
            app.ReplyOpen = true;
            app.ReplyY = UI.S(28);
            replyBox.Bounds = new Rectangle(UI.S(6), app.ReplyY + UI.S(3),
                                            UI.W - UI.S(70), UI.S(24));
            replyBox.Visible = true;
            replyBox.BringToFront();
            replyBox.Focus();
            try { Native.SipShowIM(1); } catch { }
            app.Say("输入内容后按回车或点发送", 3);
            Render();
        }

        void SendReply()
        {
            if (replyBox == null) return;
            string text = (replyBox.Text ?? "").Trim();
            HideReplyBox();
            if (text.Length == 0) { Render(); return; }
            lastPostedText = text;
            string aid = dAid;
            string root = replyRoot;
            string parent = replyParent;
            app.Say("正在发送…", 2);
            Render();
            System.Threading.Thread th = new System.Threading.Thread(delegate ()
            {
                try
                {
                    int st; string err;
                    string body = Bili.CommentAdd(aid, text, root, parent, out st, out err);
                    if (body == null) { likeMsg = "发送失败:" + err; likeDone = true; return; }
                    object ro = Json.Parse(body);
                    int code = Json.I(ro, "code");
                    likeOK = code == 0;
                    likeMsg = likeOK ? "发送成功" : ("失败 code=" + code + " " + (Json.S(ro, "message") ?? ""));
                    if (likeOK) lastPostedRpid = Json.L(ro, "data.rpid").ToString();
                    if (likeOK) reloadAfterPost = true;
                    likeDone = true;
                }
                catch (Exception e) { likeMsg = e.GetType().Name; likeDone = true; }
            });
            th.IsBackground = true;
            th.Start();
        }

        void HideReplyBox()
        {
            if (replyBox != null) replyBox.Visible = false;
            app.ReplyOpen = false;
            try { Native.SipShowIM(0); } catch { }
        }

        // ==================== 相关推荐 / 作者主页 ====================

        void OpenRelated()
        {
            if (dBvid == null) { app.Say("还没有视频信息", 2); return; }
            NavState ns = Navigate(8);
            ns.Title = "相关推荐";
            app.ExtraTitle = ns.Title;
            app.ExtraRows = new string[0];
            app.ExtraSubs = new string[0];
            app.ExtraDeletable = false;
            app.ExtraShowSort = false;
            app.ExtraLoading = true;
            Render();
            LoadRelated();
        }

        void LoadRelated()
        {
            string bv = dBvid;
            System.Threading.Thread th = new System.Threading.Thread(delegate ()
            {
                try
                {
                    int st; string err;
                    string body = Bili.Get("/x/web-interface/archive/related?bvid=" + bv, out st, out err);
                    if (body == null) { SetExErr(8, err); SetExReady(8, true); return; }
                    object root = Json.Parse(body);
                    ArrayList list = Json.A(root, "data");
                    if (list == null) { SetExRows(8, new string[0]); SetExSubs(8, new string[0]); SetExReady(8, true); return; }
                    string[] rows = new string[list.Count];
                    string[] subs = new string[list.Count];
                    string[] ids = new string[list.Count];
                    for (int i = 0; i < list.Count; i++)
                    {
                        Hashtable it = list[i] as Hashtable;
                        if (it == null) continue;
                        Hashtable ow = Json.Get(it, "owner") as Hashtable;
                        rows[i] = Json.S(it, "title") ?? "?";
                        subs[i] = (ow == null ? "?" : Json.S(ow, "name")) + "　"
                                + FmtView((int)Json.L(it, "stat.view"));
                        string bv2 = Json.S(it, "bvid");
                        ids[i] = bv2 ?? "";
                    }
                    SetExRows(8, rows); SetExSubs(8, subs); SetExIds(8, ids); SetExErr(8, null); SetExReady(8, true);
                    Log("相关推荐 OK " + rows.Length);
                }
                catch (Exception e) { SetExErr(8, e.GetType().Name); SetExReady(8, true); }
            });
            th.IsBackground = true;
            th.Start();
        }

        void OpenSpace()
        {
            if (dUpMid <= 0) { app.Say("还没有作者信息", 2); return; }
            OpenSpaceByMid(dUpMid, dUpName);
        }

        void OpenSpaceByMid(long mid, string name)
        {
            NavState ns = Navigate(9);
            ns.Title = "作者：" + (name ?? mid.ToString());
            ns.Arg = mid.ToString();
            app.ExtraTitle = ns.Title;
            app.ExtraRows = new string[0];
            app.ExtraSubs = new string[0];
            app.ExtraDeletable = false;
            app.ExtraShowSort = false;
            app.ExtraLoading = true;
            Render();
            LoadSpace(mid);
        }

        /// <summary>个人主页页签：0 视频 1 点赞 2 收藏。</summary>
        void LoadProfileTab()
        {
            long mid = 0;
            try { mid = long.Parse(app.ProfMid); } catch { }
            if (mid <= 0) { app.Say("还没拿到 UID", 2); Render(); return; }
            if (app.ProfTab == 0) { LoadSpace(mid); return; }
            if (app.ProfTab == 1) { LoadLiked(mid); return; }
            app.Say("收藏夹下一步做", 2);
            Render();
        }

        void LoadLiked(long mid)
        {
            app.Say("正在加载点赞的视频…", 2);
            Render();
            System.Threading.Thread th = new System.Threading.Thread(delegate ()
            {
                try
                {
                    int st; string err;
                    string body = Bili.UserLiked(mid, 1, out st, out err);
                    if (body == null) { app.Say("加载失败 " + err, 2); return; }
                    object root = Json.Parse(body);
                    ArrayList list = Json.A(root, "data.list");
                    if (list == null || list.Count == 0) { app.Say("没有点赞的视频", 2); return; }
                    string[][] items = new string[list.Count][];
                    for (int i = 0; i < list.Count; i++)
                    {
                        Hashtable it = list[i] as Hashtable;
                        if (it == null) continue;
                        items[i] = new string[] {
                            Json.S(it, "title"),
                            "UP:" + Json.S(it, "owner.name") + "　" + FmtView(Json.I(it, "stat.view")),
                            Json.S(it, "bvid") ?? "" };
                    }
                    likedItems = items;
                    likedReady = true;
                }
                catch (Exception e) { app.Say("异常 " + e.GetType().Name, 2); }
            });
            th.IsBackground = true;
            th.Start();
        }

        static volatile bool likedReady;
        static string[][] likedItems;

        void LoadSpace(long mid)
        {
            System.Threading.Thread th = new System.Threading.Thread(delegate ()
            {
                try
                {
                    System.Collections.Hashtable q = new System.Collections.Hashtable();
                    q["mid"] = mid.ToString();
                    q["ps"] = "20";
                    q["pn"] = "1";
                    q["order"] = "pubdate";
                    q["platform"] = "web";
                    q["web_location"] = "1550101";
                    q["dm_img_list"] = "[]";
                    q["dm_img_str"] = "V2ViR0wgMS4wIChPcGVuR0wgRVMgMi4wIENocm9taXVtKQ";
                    q["dm_cover_img_str"] = "QU5HTEUgKEludGVsLCBJbnRlbChSKSBVSEQgR3JhcGhpY3MgNjMwKQ";
                    q["dm_img_inter"] = "{\"ds\":[],\"wh\":[0,0,0],\"of\":[0,0,0]}";
                    string path = Wbi.Sign("/x/space/wbi/arc/search", q);
                    int st = 0; string err = null;
                    string body = null;
                    if (path != null)
                    {
                        TlsHttp.cookie = Bili.Cookie();
                        TlsHttp.referer = "https://space.bilibili.com/" + mid;
                        body = TlsHttp.Get("api.bilibili.com", path, out st, out err);
                        TlsHttp.referer = null;
                    }
                    if (body == null) { SetExErr(9, "加载失败 " + (err ?? "")); SetExReady(9, true); return; }
                    object root = Json.Parse(body);
                    int code = Json.I(root, "code");
                    if (code != 0) { SetExErr(9, "code=" + code + " " + (Json.S(root, "message") ?? "")); SetExReady(9, true); return; }
                    ArrayList vl = Json.A(root, "data.list.vlist");
                    if (vl == null) { SetExRows(9, new string[0]); SetExSubs(9, new string[0]); SetExReady(9, true); return; }
                    string[] rows = new string[vl.Count];
                    string[] subs = new string[vl.Count];
                    string[] ids = new string[vl.Count];
                    for (int i = 0; i < vl.Count; i++)
                    {
                        Hashtable it = vl[i] as Hashtable;
                        if (it == null) continue;
                        rows[i] = Json.S(it, "title") ?? "?";
                        subs[i] = "播放 " + FmtView((int)Json.L(it, "play")) + "　" + (Json.S(it, "length") ?? "");
                        ids[i] = Json.S(it, "bvid") ?? "";
                    }
                    SetExRows(9, rows); SetExSubs(9, subs); SetExIds(9, ids); SetExErr(9, null); SetExReady(9, true);
                    Log("作者投稿 OK " + rows.Length);
                }
                catch (Exception e) { SetExErr(9, e.GetType().Name); SetExReady(9, true); }
            });
            th.IsBackground = true;
            th.Start();
        }

        // ==================== 分享 / 下载 ====================

        void ShareLink()
        {
            if (dBvid == null || dBvid.Length == 0) { app.Say("还没有视频信息", 2); return; }
            string url = "https://www.bilibili.com/video/" + dBvid;
            try
            {
                System.Windows.Forms.Clipboard.SetDataObject(url);
                app.Say("链接已复制：" + url, 3);
                Log("分享 " + url);
                return;
            }
            catch (Exception e) { Log("剪贴板失败 " + e.GetType().Name); }
            try
            {
                string f = AppDir() + "\\data\\share.txt";
                using (System.IO.StreamWriter w = new System.IO.StreamWriter(f, false, System.Text.Encoding.UTF8))
                    w.WriteLine(url);
                app.Say("已写入 data\\share.txt", 3);
            }
            catch { app.Say("分享失败", 2); }
        }

        void DownloadCurrent()
        {
            if (dAid == null) { app.Say("还没有视频信息", 2); return; }
            forceDownload = true;
            ResolvePlayUrl();
        }

        static int lastActiveAt;
        bool exPressed, exDragging, exBarDrag;
        int exPressY, exDragStart;
        bool detPressed, detDragging;
        int detPressY, detScrollStart;

        /// <summary>重新拉第一页推荐。</summary>
        void ReloadHome()
        {
            app.Say("正在刷新…", 1.5);
            app.Loading = true;
            app.LoadError = null;
            Render();
            NetSelfTest();
        }

        /// <summary>把屏幕 y 映射成滚动位置（拖首页滚动条用）。</summary>
        void DragBarTo(int y)
        {
            int thumbH, thumbY;
            app.ThumbRect(out thumbH, out thumbY);
            int track = app.ListH - thumbH;
            if (track <= 0) return;
            int rel = y - app.ListTop - thumbH / 2;
            app.ScrollPx = (int)((long)rel * app.MaxScroll / track);
            app.ClampScroll();
        }

        /// <summary>附加页抬起：判定拖动 / 点击。</summary>
        void ExtraMouseUp(int x, int y)
        {
            if (exBarDrag) { exBarDrag = false; return; }
            exPressed = false;
            if (exDragging)
            {
                // 快到底就加载下一页
                if (app.Page == 7 && cmtHasMore && !cmtLoading
                    && app.ExtraScroll >= app.ExMaxScroll - UI.S(40))
                {
                    LoadComments(cmtNextPage++);
                }
                if (app.Page == 10 && app.HistOnline && histHasMore && !histLoading
                    && app.ExtraScroll >= app.ExMaxScroll - UI.S(40))
                {
                    LoadOnlineHistoryAt(true);
                }
                return;
            }

            if (app.Page == 7)
            {
                int ci = (y - app.ExtraListTop + app.ExtraScroll) / app.CmtRowH;
                if (ci >= 0 && ci < app.Comments.Count && y >= app.ExtraListTop)
                {
                    app.CmtSel = ci;
                    app.CmtMenuItems = (cmtRoot == null)
                        ? new string[] { "回复", "点赞", "查看回复", "复制", "查看详细评论", "查看Ta的主页" }
                        : new string[] { "回复", "点赞", "复制", "查看详细评论", "查看Ta的主页" };
                    app.CmtMenu = true;
                    Render();
                }
                return;
            }

            // 按行高算术定位（不再依赖 ExtraRowY 数组）：先算点中了第几行
            int hitIdx = -1;
            if (y >= app.ExtraListTop && app.ExtraRowH > 0)
            {
                hitIdx = (y - app.ExtraListTop + app.ExtraScroll) / app.ExtraRowH;
                if (hitIdx < 0 || hitIdx >= app.ExtraRows.Length) hitIdx = -1;
            }
            for (int i = 0; i < app.ExtraCount; i++)
            {
                if (i != hitIdx) continue;
                if (app.Page == 13 && favIds != null && i < favIds.Length)
                {
                    OpenFavFolder(favIds[i], app.ExtraRows[i]);
                    return;
                }
                if (app.Page == 19)
                {
                    string fbv = ExIds(19) != null && i < ExIds(19).Length ? ExIds(19)[i] : null;
                    if (fbv != null && fbv.Length > 0) { app.BeginDetail(); Render(); OpenDetail(fbv); }
                    else { app.Say("该视频已失效", 2); Render(); }
                    return;
                }
                if (app.ExtraDeletable && x >= UI.W - UI.S(34))
                {
                    if (app.Page == 10) { History.RemoveAt(i); OpenHistory(); }
                    return;
                }
                if (app.Page == 11)
                {
                    string f = AppDir() + "\\data\\cache\\" + app.ExtraRows[i] + ".mp4";
                    if (System.IO.File.Exists(f)) LaunchPlayer(f);
                    return;
                }
                if (app.Page == 7) return;          // 评论不可点
                string[] ids = ExIds(app.Page);
                string bv = (ids != null && i < ids.Length) ? ids[i] : null;
                if (bv != null && bv.Length > 0) OpenDetail(bv);
                return;
            }

        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            // 回复输入条打开时不处理拖动
            if (app.ReplyOpen) return;

            // 收藏夹选择框拖动
            if (app.FavPicker)
            {
                if (favBarDrag) { ScrollFavTo(e.Y); return; }
                int fdy = e.Y - favPressY;
                if (!favDragged && Math.Abs(fdy) > UI.S(6)) favDragged = true;
                if (favDragged)
                {
                    app.FavScroll = favDragStart - fdy;
                    if (app.FavScroll < 0) app.FavScroll = 0;
                    if (app.FavScroll > app.FavMaxScroll) app.FavScroll = app.FavMaxScroll;
                    Render();
                }
                return;
            }

            // 滚动条拖动（附加页 / 详情页 / 评论页）
            if (exBarDrag)
            {
                int track = app.ExtraListH - UI.S(24);
                if (track > 0)
                {
                    int rel = e.Y - app.ExtraListTop - UI.S(12);
                    app.ExtraScroll = (int)((long)rel * app.ExMaxScroll / track);
                    if (app.ExtraScroll < 0) app.ExtraScroll = 0;
                    if (app.ExtraScroll > app.ExMaxScroll) app.ExtraScroll = app.ExMaxScroll;
                    Render();
                }
                return;
            }

            // 详情页内容拖动
            if (detPressed)
            {
                int ddy = e.Y - detPressY;
                if (!detDragging && Math.Abs(ddy) > UI.S(6)) { detDragging = true; pressAt = 0; }
                if (detDragging)
                {
                    app.DetailScroll = detScrollStart - ddy;
                    if (app.DetailScroll < 0) app.DetailScroll = 0;
                    if (app.DetailScroll > app.DetailMax) app.DetailScroll = app.DetailMax;
                    Render();
                }
                return;
            }

            // 附加页（评论/相关/作者/历史/下载/评论详情）拖动
            if (exPressed)
            {
                int edy = e.Y - exPressY;
                if (!exDragging && Math.Abs(edy) > UI.S(6)) exDragging = true;
                if (exDragging)
                {
                    app.ExtraScroll = exDragStart - edy;
                    if (app.ExtraScroll < 0) app.ExtraScroll = 0;
                    if (app.ExtraScroll > app.ExMaxScroll) app.ExtraScroll = app.ExMaxScroll;
                    Render();
                }
                return;
            }

            // 首页 / 搜索结果列表拖动
            if (!pressedList) return;
            int dy = e.Y - pressY;
            if (!dragging && Math.Abs(dy) > UI.S(6)) dragging = true;
            if (!dragging) return;
            app.ScrollPx = dragStart - dy;
            app.ClampScroll();
            RenderList();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (app.FavPicker)
            {
                if (favBarDrag) { favBarDrag = false; return; }
                FavPickerUp(e.X, e.Y);
                return;
            }
            if (detPressed)
            {
                detPressed = false;
                if (detDragging) { detDragging = false; pressAt = 0; return; }
                // 没拖动：先看是不是长按（复制简介），否则当点击分P
                if (pressAt > 0)
                {
                    int held = Environment.TickCount - pressAt;
                    pressAt = 0;
                    if (held >= 700) { app.AskCopyDesc = true; Render(); return; }
                }
                int hit = app.HitPart(e.Y);
                if (hit >= 0)
                {
                    app.SelP = hit;
                    app.Say("已选 P" + (hit + 1), 1.5);
                    Render();
                }
                return;
            }
            if (exPressed) { ExtraMouseUp(e.X, e.Y); return; }
            if (!pressedList) return;

            bool wasDrag = dragging;
            bool tap = !dragging && Math.Abs(e.Y - pressY) <= UI.S(10);
            bool wasBar = pressedBar;
            pressedList = false;
            dragging = false;
            pressedBar = false;

            if (wasDrag) { RenderList(); MaybeAutoLoad(); }
            if (!tap || wasBar) return;

            int r = app.RowAt(e.Y);
            if (r < 0) return;
            if (r >= app.Items.Length) { StartLoadMore(); return; }

            string vid = app.Items[r].Length > 2 ? app.Items[r][2] : null;
            app.Sel = r;
            if (vid == null || (!vid.StartsWith("BV") && !vid.StartsWith("av")))
            {
                app.Say(app.HomeCat == 4 ? "直播播放后续版本支持" : "番剧详情页后续版本支持", 2.5);
                Render();
                return;
            }
            app.BeginDetail();
            Render();
            OpenDetail(vid);
        }

        /// <summary>解析播放地址（单流 MP4，qn=32 即 480P）。</summary>
        void ResolvePlayUrl()
        {
            if (app.DPages == null || app.DPages.Length == 0) { app.Say("没有分P信息", 2); Render(); return; }
            int p2 = app.SelP;
            if (p2 < 0 || p2 >= app.DPages.Length) p2 = 0;
            string bvid = dBvid;
            string cid = app.DPages[p2].Length > 2 ? app.DPages[p2][2] : null;
            if (bvid == null || cid == null) { app.Say("缺少 bvid/cid", 2); Render(); return; }

            app.Say("正在解析播放地址…", 3);
            Render();
            Log("playurl bvid=" + bvid + " cid=" + cid);

            System.Threading.Thread th = new System.Threading.Thread(delegate ()
            {
                try
                {
                    int st; string err;
                    string body = Bili.PlayUrl(bvid, cid, Settings.Quality, out st, out err);
                    if (body == null) { Log("playurl FAIL " + err); playMsg = "解析失败：" + err; playReady = true; return; }
                    Log("playurl body " + body.Length + "B");

                    object root = Json.Parse(body);
                    int code = Json.I(root, "code");
                    if (code == -412 || code == -352 || code == -403)
                    {
                        // 指纹被判失效：清掉重抓，再试一次
                        Log("playurl 风控 " + code + "，换指纹重试");
                        Bili.InvalidateBuvid();
                        string e2;
                        Bili.EnsureBuvid(out e2);
                        body = Bili.PlayUrl(bvid, cid, Settings.Quality, out st, out err);
                        if (body == null) { playMsg = "解析失败：" + err; playReady = true; return; }
                        root = Json.Parse(body);
                        code = Json.I(root, "code");
                    }
                    if (code != 0)
                    {
                        string hint = "";
                        if (code == -412) hint = "（风控，可能要登录）";
                        else if (code == -403) hint = "（无权限）";
                        else if (code == -404) hint = "（视频不存在）";
                        playMsg = "接口 code=" + code + hint + " " + (Json.S(root, "message") ?? "");
                        Log("playurl " + playMsg);
                        playReady = true;
                        return;
                    }

                    ArrayList durl = Json.A(root, "data.durl");
                    if (durl == null || durl.Count == 0)
                    {
                        playMsg = "没有 durl（可能需要登录或该视频不支持 MP4）";
                        Log("playurl " + playMsg);
                        playReady = true;
                        return;
                    }
                    Hashtable d0 = durl[0] as Hashtable;
                    string url = Json.S(d0, "url");
                    int size = Json.I(d0, "size");
                    int qn = Json.I(root, "data.quality");
                    int segs = durl.Count;
                    playUrl = url;
                    playMsg = "已解析 " + QualName(qn) + "，"
                            + (size / 1024 / 1024) + "MB" + (segs > 1 ? "（" + segs + " 段）" : "");

                    // 候选线路。优先 http：媒体流不需要 TLS，纯 TCP 快得多，
                    // 而且能绕开"新节点只认 GCM、而我们的 GHASH 还没优化"这个问题。
                    System.Collections.ArrayList raw = new System.Collections.ArrayList();
                    if (url != null) raw.Add(url);
                    ArrayList backups = Json.A(d0, "backup_url");
                    if (backups != null)
                        for (int bi = 0; bi < backups.Count && bi < 3; bi++)
                            if (backups[bi] is string) raw.Add((string)backups[bi]);

                    System.Collections.ArrayList cands = new System.Collections.ArrayList();
                    // 1) 先放 http 版本（只对 443/无端口的 URL 换协议；非标端口多半只认 https）
                    for (int ci = 0; ci < raw.Count; ci++)
                    {
                        string hp, pqp; int pt; bool ssl;
                        if (!ParseUrl((string)raw[ci], out hp, out pt, out pqp, out ssl)) continue;
                        if (ssl && pt == 443)
                            cands.Add("http://" + hp + "/" + pqp.TrimStart('/'));
                    }
                    // 2) 再放原始 https 线路
                    for (int ci = 0; ci < raw.Count; ci++) cands.Add((string)raw[ci]);

                    Log("playurl 候选线路 " + cands.Count + " 条（http 优先）");

                    // 内置播放器在 CF 上不可行（COM 接口转换 E_NOTIMPL），
                    // 直接走"下载后播"，但先把线路探活出来，避免下到 302 页面。
                    string picked2 = null;
                    for (int ci = 0; ci < cands.Count && picked2 == null; ci++)
                    {
                        string cand = (string)cands[ci];
                        string why, fin;
                        bool okp = StreamProxy.Probe(cand, out fin, out why);
                        Log("探活 " + (okp ? "OK  " : "失败(" + why + ") ") + cand.Substring(0, Math.Min(60, cand.Length)));
                        if (okp) picked2 = fin;
                    }

                    // 全部转成 http 地址再下载：
                    // HttpDownload 会跟随 302，而 TlsClient.GetToFile 不会（会把跳转页存成 mp4）。
                    System.Collections.ArrayList order = new System.Collections.ArrayList();
                    System.Collections.Hashtable seen = new System.Collections.Hashtable();
                    if (picked2 != null && !seen.ContainsKey(picked2)) { order.Add(picked2); seen[picked2] = 1; }
                    for (int ci = 0; ci < cands.Count; ci++)
                    {
                        string c0 = (string)cands[ci];
                        string h1, p1; int po1; bool ss1;
                        if (!URL.Split(c0, out h1, out po1, out p1, out ss1)) continue;
                        string httpUrl = ss1 ? ("http://" + h1 + ":" + 80 + p1) : c0;
                        if (!seen.ContainsKey(httpUrl)) { order.Add(httpUrl); seen[httpUrl] = 1; }
                    }

                    // 先试内置播放器（本地代理 + DirectShow）
                    lastCands = order;
                    lastCid = cid;
                    lastSize = size;

                    // 在线播放：代理提供本地 HTTP 流，交给 CorePlayer 播放
                    if (!forceDownload && Settings.PlayMode == 0 && picked2 != null)
                    {
                        string perr4;
                        if (StreamProxy.Start(picked2, "https://www.bilibili.com/", out perr4))
                        {
                            string localUrl = "http://127.0.0.1:" + StreamProxy.Port + "/v.mp4";
                            if (LaunchPlayer(localUrl))
                            {
                                History.Add(dBvid, dTitle);
                            Log("在线播放 " + localUrl);
                                playReady = true;
                                return;
                            }
                        }
                        else Log("代理启动失败：" + perr4);
                    }

                    forceDownload = false;
                    StartDownload(order, cid, size, false);

                    Log("playurl OK qn=" + qn + " size=" + size + " segs=" + segs);
                    Log("playurl url=" + (url == null ? "null" : url.Substring(0, Math.Min(110, url.Length))));
                    playReady = true;
                }
                catch (Exception ex) { playMsg = ex.GetType().Name; Log("playurl EX " + ex.Message); playReady = true; }
            });
            th.IsBackground = true;
            th.Start();
        }

        // ---- 搜索
        System.Windows.Forms.TextBox searchBox;
        static volatile bool searchReady;
        static volatile string[][] searchItems;
        static volatile string searchErr;
        static string searchWord;
        static int searchGen;
        static string[][] homeItems;
        static int homeSel, homeScroll;
        static int searchMinUntil;

        static volatile bool homePersonalized;
        static volatile bool dlReady;
        static volatile bool dlRepaint;
        static volatile string dlMsg;
        static volatile string dlFile;

        /// <summary>下载 CDN 的 MP4 到本地缓存，完成后交给系统播放器。</summary>
        static volatile bool launched;

        // ---- 内置播放器
        static volatile string playerUrl;
        static System.Collections.ArrayList lastCands;
        static string lastCid;
        static long lastSize;
        static volatile bool moovWarned;
        static long dlStartMs, dlLastMs;
        static long dlLastGot;

        void StartDownload(System.Collections.ArrayList candidates, string cid, long size, bool progressive)
        {
            if (candidates == null || candidates.Count == 0) return;
            app.Downloading = true;
            app.DownloadActive = true;
            app.DlPct = 0;
            app.DlGot = 0;
            app.DlTotal = 0;
            app.DlCaption = "正在下载视频";
            app.DlEtaSec = -1;
            Render();

            string dir = AppDir() + "\\data\\cache";
            try { if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir); }
            catch (Exception ex) { dlMsg = "无法创建缓存目录"; dlReady = true; Log("mkdir 失败 " + ex.Message); return; }
            string file = dir + "\\" + cid + ".mp4";

            // 边下边播：先把文件撑到全尺寸，下载够一段就开播
            long launchAt = size > 0 ? size / 4 : 4L * 1024 * 1024;
            if (!progressive) launchAt = long.MaxValue;
            if (launchAt > 12L * 1024 * 1024) launchAt = 12L * 1024 * 1024;
            if (launchAt < 4L * 1024 * 1024) launchAt = 4L * 1024 * 1024;
            launched = false;
            moovWarned = false;
            HttpDownload.Cancel = false;
            dlStartMs = Environment.TickCount;
            dlLastMs = dlStartMs;
            dlLastGot = 0;
            Log("边下边播 预分配=" + size + " 开播阈值=" + launchAt);

            System.Threading.Thread th = new System.Threading.Thread(delegate ()
            {
                string lastErr = "没有可用线路";
                for (int ci = 0; ci < candidates.Count; ci++)
                {
                    string url = (string)candidates[ci];
                    string host; int port; string pathq; bool https;
                    if (!ParseUrl(url, out host, out port, out pathq, out https)) { lastErr = "URL 解析失败"; continue; }
                    Log("尝试线路 " + (ci + 1) + "/" + candidates.Count + " " + host + ":" + port + (https ? " https" : " http"));
                    try
                    {
                        long total = 0; string err; bool ok;
                        HttpDownload.OnLog = delegate (string m) { Log("dl> " + m); };
                        if (https)
                        {
                            TlsClient c = new TlsClient();
                            c.MediaMode = true;
                            c.Log = delegate (string m) { Log("dl> " + m); };
                            ok = c.GetToFile(host, port, pathq, "https://www.bilibili.com/", file,
                                delegate (long got, long tot)
                                {
                                    app.DlGot = got;
                                    if (tot > 0) app.DlTotal = tot;
                                    app.DlPct = tot > 0 ? (int)(got * 100 / tot) : 0;

                                    // ETA：每 2 秒用一次滑动速度估算
                                    long now = Environment.TickCount;
                                    if (now - dlLastMs >= 2000 && got > dlLastGot)
                                    {
                                        long dt = now - dlLastMs;
                                        long db = got - dlLastGot;
                                        if (db > 0 && tot > got)
                                            app.DlEtaSec = (int)((tot - got) * dt / db / 1000);
                                        dlLastMs = now;
                                        dlLastGot = got;
                                    }
                                    dlRepaint = true;
                                }, out total, out err);
                            c.Close();
                        }
                        else
                        {
                            HttpDownload.Preallocate = progressive ? 0 : size;
                            ok = HttpDownload.GetToFile(host, port, pathq, "https://www.bilibili.com/", file,
                                delegate (long got, long tot)
                                {
                                    app.DlGot = got;
                                    if (tot > 0) app.DlTotal = tot;
                                    app.DlPct = tot > 0 ? (int)(got * 100 / tot) : 0;

                                    // ETA：每 2 秒用一次滑动速度估算
                                    long now = Environment.TickCount;
                                    if (now - dlLastMs >= 2000 && got > dlLastGot)
                                    {
                                        long dt = now - dlLastMs;
                                        long db = got - dlLastGot;
                                        if (db > 0 && tot > got)
                                            app.DlEtaSec = (int)((tot - got) * dt / db / 1000);
                                        dlLastMs = now;
                                        dlLastGot = got;
                                    }
                                    dlRepaint = true;
                                    if (progressive && !launched && got >= launchAt)
                                    {
                                        if (MOOV.Has(file, got))
                                        {
                                            launched = true;
                                            dlFile = file;     // 定时器拉起播放器，下载继续
                                            dlMsg = "已缓冲 " + (got / 1024 / 1024) + "MB，开始播放";
                                            dlReady = true;
                                        }
                                        else if (!moovWarned)
                                        {
                                            moovWarned = true;
                                            Log("前 " + (got / 1024 / 1024) + "MB 里没有 moov，等下载完成再播");
                                            dlMsg = "索引在文件尾部，改为下载完再播";
                                            dlReady = true;
                                        }
                                    }
                                }, out total, out err);
                        }

                        if (ok)
                        {
                            app.Downloading = false;
                            app.DownloadActive = false;
                            app.DlPct = 100;
                            if (!launched) { dlFile = file; launched = true; }
                            dlMsg = "下载完成 " + (total / 1024 / 1024) + "MB，正在打开…";
                            Log("download OK " + total + "B");
                            if (Settings.AutoClean)
                            {
                                int del = Cache.Clean(dir, Settings.CacheMB);
                                Log("播放后清理缓存，删除 " + del + " 个");
                            }
                            dlReady = true;
                            return;
                        }
                        lastErr = err;
                        Log("线路 " + (ci + 1) + " 失败: " + err);
                    }
                    catch (Exception ex2) { lastErr = ex2.GetType().Name; Log("线路异常 " + ex2.Message); }
                }

                app.Downloading = false;
                app.DownloadActive = false;
                dlMsg = "下载失败：" + lastErr;
                Log("download FAIL " + lastErr);
                dlReady = true;
            });
            th.IsBackground = true;
            th.Start();
        }

        /// <summary>拆 https://host:port/path?query</summary>
        static bool ParseUrl(string url, out string host, out int port, out string pathq, out bool https)
        {
            host = null; port = 443; pathq = "/"; https = true;
            try
            {
                string rest = url;
                int scheme = rest.IndexOf("://");
                if (scheme >= 0)
                {
                    https = rest.Substring(0, scheme).ToLower() == "https";
                    rest = rest.Substring(scheme + 3);
                }
                else https = false;

                int slash = rest.IndexOf('/');
                string hostport = slash >= 0 ? rest.Substring(0, slash) : rest;
                pathq = slash >= 0 ? rest.Substring(slash) : "/";
                int colon = hostport.LastIndexOf(':');
                if (colon > 0) { host = hostport.Substring(0, colon); port = int.Parse(hostport.Substring(colon + 1)); }
                else { host = hostport; port = https ? 443 : 80; }
                return host.Length > 0;
            }
            catch { return false; }
        }

        /// <summary>找 CorePlayer（在线播放交给它，软解 H.264 在 HD2 上很稳）。</summary>
        static string FindPlayer()
        {
            // 先看缓存（避免每次播放都去扫 Program Files）
            string cached = Settings.PlayerExe;
            if (cached != null && cached.Length > 0)
            {
                try { if (System.IO.File.Exists(cached)) return cached; } catch { }
            }

            string[] known = {
                "\\\\Program Files\\\\CorePlayer\\\\CorePlayer.exe",
                "\\\\Program Files\\\\CorePlayer\\\\player.exe",
                "\\\\Program Files\\\\CorePlayer.exe",
                "\\\\Storage Card\\\\Program Files\\\\CorePlayer\\\\CorePlayer.exe",
                "\\\\Storage Card2\\\\Program Files\\\\CorePlayer\\\\CorePlayer.exe",
                "\\\\Storage Card3\\\\Program Files\\\\CorePlayer\\\\CorePlayer.exe",
                "\\\\Storage Card4\\\\Program Files\\\\CorePlayer\\\\CorePlayer.exe",
                "\\\\Storage Card5\\\\Program Files\\\\CorePlayer\\\\CorePlayer.exe",
                "\\\\Storage Card6\\\\Program Files\\\\CorePlayer\\\\CorePlayer.exe",
                "\\\\Storage Card7\\\\Program Files\\\\CorePlayer\\\\CorePlayer.exe",
                "\\\\Storage Card8\\\\Program Files\\\\CorePlayer\\\\CorePlayer.exe",
                "\\\\Storage Card9\\\\Program Files\\\\CorePlayer\\\\CorePlayer.exe",
                "\\\\Storage Card\\\\Program Files\\\\CorePlayer\\\\player.exe",
                "\\\\Storage Card2\\\\Program Files\\\\CorePlayer\\\\player.exe",
                "\\\\Storage Card3\\\\Program Files\\\\CorePlayer\\\\player.exe",
                "\\\\Storage Card4\\\\Program Files\\\\CorePlayer\\\\player.exe",
                "\\\\Storage Card5\\\\Program Files\\\\CorePlayer\\\\player.exe",
                "\\\\Storage Card6\\\\Program Files\\\\CorePlayer\\\\player.exe",
                "\\\\Storage Card7\\\\Program Files\\\\CorePlayer\\\\player.exe",
                "\\\\Storage Card8\\\\Program Files\\\\CorePlayer\\\\player.exe",
                "\\\\Storage Card9\\\\Program Files\\\\CorePlayer\\\\player.exe",
            };
            for (int i = 0; i < known.Length; i++)
            {
                try
                {
                    if (System.IO.File.Exists(known[i]))
                    {
                        Settings.PlayerExe = known[i];
                        Log("播放器路径已缓存: " + known[i]);
                        return known[i];
                    }
                }
                catch { }
            }

            // 扫 Program Files 下两层，找 CorePlayer 目录里的可执行文件
            string[] roots = {
                "\\Program Files",
                "\\Storage Card\\Program Files", "\\Storage Card2\\Program Files",
                "\\Storage Card3\\Program Files", "\\Storage Card4\\Program Files",
                "\\Storage Card5\\Program Files", "\\Storage Card6\\Program Files",
                "\\Storage Card7\\Program Files", "\\Storage Card8\\Program Files",
                "\\Storage Card9\\Program Files" };
            for (int r = 0; r < roots.Length; r++)
            {
                string found = ScanForPlayer(roots[r], 2);
                if (found != null) { Settings.PlayerExe = found; Log("播放器路径已缓存: " + found); return found; }
            }
            return null;
        }

        static string ScanForPlayer(string dir, int depth)
        {
            if (depth < 0) return null;
            try
            {
                bool inCore = dir.ToLower().IndexOf("coreplayer") >= 0;
                string[] files = System.IO.Directory.GetFiles(dir);
                for (int i = 0; i < files.Length; i++)
                {
                    string n = System.IO.Path.GetFileName(files[i]).ToLower();
                    if (n == "coreplayer.exe") return files[i];
                    if (inCore && (n == "player.exe" || n == "tcpmp.exe")) return files[i];
                }
                if (depth > 0)
                {
                    string[] subs = System.IO.Directory.GetDirectories(dir);
                    for (int i = 0; i < subs.Length; i++)
                    {
                        string f = ScanForPlayer(subs[i], depth - 1);
                        if (f != null) return f;
                    }
                }
            }
            catch { }
            return null;
        }

        static string QualName(int qn)
        {
            return qn >= 80 ? "1080P" : qn >= 64 ? "720P" : qn >= 32 ? "480P" : "360P";
        }

        /// <summary>启动外部播放器，工作目录设成它自己所在目录。</summary>
        static bool StartPlayer(string exe, string args)
        {
            string dir = System.IO.Path.GetDirectoryName(exe);
            string old = null;
            try { old = System.IO.Directory.GetCurrentDirectory(); System.IO.Directory.SetCurrentDirectory(dir); }
            catch { }
            bool ok = false;
            try
            {
                System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo();
                psi.FileName = exe;
                psi.Arguments = args;
                try { psi.WorkingDirectory = dir; } catch { }
                System.Diagnostics.Process.Start(psi);
                ok = true;
                Log("启动播放器 OK  exe=" + exe + "  args=" + (args == null || args.Length == 0 ? "(无)" : args));
            }
            catch (Exception e) { Log("启动播放器失败 " + e.GetType().Name + " " + e.Message); }
            finally { if (old != null) { try { System.IO.Directory.SetCurrentDirectory(old); } catch { } } }
            return ok;
        }



        /// <summary>把地址交给 CorePlayer 播放。</summary>
        static bool LaunchPlayer(string target)
        {
            string exe = FindPlayer();
            if (exe == null)
            {
                Log("未找到 CorePlayer，无法播放");
                return false;
            }
            return StartPlayer(exe, "\"" + target + "\"");
        }

        /// <summary>抓视频详情（标题/简介/分P/统计）。</summary>
        void OpenDetail(string bvid)
        {
            if (bvid == null || bvid.Length == 0)
            {
                detailPages = null; dTitle = null; dMeta = null; dDesc = null;
                dErr = "没有 BV 号"; detailReady = true;
                return;
            }
            NavState ns = Navigate(1);
            ns.Bvid = bvid;
            ns.Arg = bvid;
            app.BeginDetail();
            Render();

            bool isAid = bvid.StartsWith("av") || bvid.StartsWith("AV");
            string dpath = isAid
                ? "/x/web-interface/view?aid=" + bvid.Substring(2)
                : "/x/web-interface/view?bvid=" + bvid;
            Log("detail " + bvid);
            System.Threading.Thread th = new System.Threading.Thread(delegate ()
            {
                try
                {
                    int st; string err;
                    string body = Bili.Get(dpath, out st, out err);
                    if (body == null) { dErr = err; detailReady = true; return; }
                    object root = Json.Parse(body);
                    int code = Json.I(root, "code");
                    if (code != 0)
                    {
                        dErr = "接口 code=" + code + " " + (Json.S(root, "message") ?? "");
                        detailReady = true;
                        return;
                    }
                    Hashtable d = Json.Get(root, "data") as Hashtable;
                    if (d == null) { dErr = "没有 data"; detailReady = true; return; }

                    dTitle = Json.S(d, "title");
                    dAid = Json.L(d, "aid").ToString();
                    dBvid = Json.S(d, "bvid") ?? bvid;
                    string up = Json.S(d, "owner.name");
                    dUpName = up;
                    Hashtable owner = Json.Get(d, "owner") as Hashtable;
                    dUpMid = owner == null ? 0 : Json.L(owner, "mid");
                    string meta = up + "  ·  " + FmtView(Json.I(d, "stat.view")) + " 播放  ·  "
                                + FmtView(Json.I(d, "stat.danmaku")) + " 弹幕";
                    dMeta = meta;
                    string desc = Json.S(d, "desc");
                    dDesc = desc == null ? "" : desc;
                    long pub = Json.L(d, "pubdate");
                    if (pub > 0)
                    {
                        DateTime pt = new DateTime(1970, 1, 1).AddSeconds(pub).ToLocalTime();
                        dPubDate = pt.Year + "年" + pt.Month + "月" + pt.Day + "日";
                    }

                    ArrayList pages = Json.A(d, "pages");
                    if (pages != null && pages.Count > 0)
                    {
                        string[][] ps = new string[pages.Count][];
                        for (int i = 0; i < pages.Count; i++)
                        {
                            Hashtable p2 = pages[i] as Hashtable;
                            string part = Json.S(p2, "part");
                            if (part == null || part.Length == 0) part = "P" + (i + 1);
                            ps[i] = new string[] { "P" + (i + 1) + "  " + part,
                                                   FmtDur(Json.I(p2, "duration")),
                                                   Json.L(p2, "cid").ToString() };
                        }
                        detailPages = ps;
                        Log("detail pages=" + pages.Count);
                    }
                    else detailPages = new string[0][];

                    dErr = null;
                    detailReady = true;
                    History.Add(dBvid, dTitle);
                    Log("detail OK " + (dTitle ?? "?"));
                }
                catch (Exception ex) { dErr = ex.GetType().Name; detailReady = true; Log("detail EX " + ex.Message); }
            });
            th.IsBackground = true;
            th.Start();
        }

        void UpdateCacheText()
        {
            string dir = AppDir() + "\\data\\cache";
            long sz = Cache.SizeBytes(dir);
            int n = Cache.Count(dir);
            app.SetCacheText = "占用 " + (sz / 1024 / 1024) + " MB / " + n + " 个视频";
        }

        void OpenSettings()
        {
            Navigate(2);
            UpdateCacheText();
            Render();
        }

        /// <summary>设置页的点击：按行号改对应的值。</summary>
        void SettingsTap(int y)
        {
            IntBag rows = app.SetRowY;
            int hit = -1;
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i] < 0) continue;
                if (y >= rows[i] && y < rows[i] + UI.S(26)) { hit = i; break; }
            }
            if (hit < 0) return;

            string msg = null;
            switch (hit)
            {
                case 0:
                    Settings.PlayMode = Settings.PlayMode == 0 ? 1 : 0;
                    msg = Settings.PlayMode == 0 ? "在线播放（边下边看）" : "下载完整后播放";
                    break;
                case 1:
                    {
                        int q = Settings.Quality;
                        q = q >= 80 ? 16 : (q <= 16 ? 32 : (q <= 32 ? 64 : 80));
                        Settings.Quality = q;
                        msg = "清晰度 " + (q == 16 ? "360P" : q == 32 ? "480P" : q == 64 ? "720P" : "1080P")
                            + (q > 16 ? "（未登录会被降级）" : "");
                        break;
                    }
                case 2:
                    {
                        int c = Settings.CacheMB;
                        c = c == 200 ? 500 : c == 500 ? 1024 : c == 1024 ? 0 : 200;
                        Settings.CacheMB = c;
                        msg = c == 0 ? "缓存不限制" : "缓存上限 " + c + "MB";
                        break;
                    }
                case 3:
                    Settings.AutoClean = !Settings.AutoClean;
                    msg = Settings.AutoClean ? "自动清理：开" : "自动清理：关";
                    break;
                case 9:
                    Settings.DebugOverlay = !Settings.DebugOverlay;
                    msg = Settings.DebugOverlay ? "屏幕诊断：开（底部红条）" : "屏幕诊断：关";
                    break;
                case 5:
                    {
                        int n = Cache.CleanAll(AppDir() + "\\data\\cache", null);
                        msg = "已删除 " + n + " 个缓存文件";
                        UpdateCacheText();
                        break;
                    }
                case 6:
                    Settings.LowMem = !Settings.LowMem;
                    msg = Settings.LowMem ? "省内存：开（不缓存行位图）" : "省内存：关";
                    break;
                case 8:
                    if (Settings.SignedIn) { app.AskLogout = true; Render(); }
                    else OpenLogin();
                    return;
                case 7:
                    Settings.ExitConfirm = !Settings.ExitConfirm;
                    msg = Settings.ExitConfirm ? "退出需要确认：开" : "退出需要确认：关";
                    break;
            }
            Log("settings " + hit + " -> " + (msg ?? "?"));
            UpdateCacheText();
            if (msg != null) app.Say(msg, 2);
            Render();
        }

        /// <summary>快滚到底就自动续页（不做手动点击）。</summary>
        /// <summary>切换首页分类（照 Android HomePage.switchTab）。</summary>
        void SwitchHomeCat()
        {
            pageNum = 1;
            app.SetItems(new string[0][]);
            app.ScrollPx = 0;
            app.Sel = -1;
            app.CanLoadMore = true;
            app.LoadingMore = false;
            app.Loading = true;
            app.LoadError = null;
            Render();
            if (app.HomeCat == 2) LoadBangumi(1, 1);
            else if (app.HomeCat == 3) LoadBangumi(2, 1);
            else if (app.HomeCat == 4) LoadLive(1);
            else NetSelfTest();
        }

        /// <summary>番剧/影视索引。seasonType 1=番剧 2=影视。</summary>
        void LoadBangumi(int seasonType, int page)
        {
            System.Threading.Thread th = new System.Threading.Thread(delegate ()
            {
                try
                {
                    int st; string err;
                    string body = Bili.BangumiIndex(seasonType, page, out st, out err);
                    if (body == null) { loadErr = err; pendingItems = null; itemsReady = true; return; }
                    object root = Json.Parse(body);
                    ArrayList list = Json.A(root, "data.list");
                    if (list == null || list.Count == 0) { pendingItems = null; itemsReady = true; return; }
                    string[][] items = new string[list.Count][];
                    for (int i = 0; i < list.Count; i++)
                    {
                        Hashtable it = list[i] as Hashtable;
                        if (it == null) { items[i] = new string[] { "?", "", "" }; continue; }
                        string sid = Json.L(it, "season_id").ToString();
                        items[i] = new string[] {
                            Json.S(it, "title") ?? "?",
                            (Json.S(it, "index_show") ?? "") + "　" + (Json.S(it, "order") ?? ""),
                            sid };
                    }
                    pendingItems = items;
                    itemsReady = true;
                    Log("番剧/影视 page=" + page + " " + items.Length + " 条");
                }
                catch (Exception e) { loadErr = e.GetType().Name; pendingItems = null; itemsReady = true; }
            });
            th.IsBackground = true;
            th.Start();
        }

        /// <summary>直播推荐列表。</summary>
        void LoadLive(int page)
        {
            System.Threading.Thread th = new System.Threading.Thread(delegate ()
            {
                try
                {
                    int st; string err;
                    string body = Bili.LiveRooms(page, out st, out err);
                    if (body == null) { loadErr = err; pendingItems = null; itemsReady = true; return; }
                    object root = Json.Parse(body);
                    ArrayList list = Json.A(root, "data.list");
                    if (list == null || list.Count == 0) { pendingItems = null; itemsReady = true; return; }
                    string[][] items = new string[list.Count][];
                    for (int i = 0; i < list.Count; i++)
                    {
                        Hashtable it = list[i] as Hashtable;
                        if (it == null) { items[i] = new string[] { "?", "", "" }; continue; }
                        string rid = Json.L(it, "roomid").ToString();
                        items[i] = new string[] {
                            Json.S(it, "title") ?? "?",
                            Json.S(it, "uname") + "　" + Json.S(it, "area_name") + "　人气 " + Json.L(it, "online"),
                            "LIVE:" + rid };
                    }
                    pendingItems = items;
                    itemsReady = true;
                    Log("直播 page=" + page + " " + items.Length + " 条");
                }
                catch (Exception e) { loadErr = e.GetType().Name; pendingItems = null; itemsReady = true; }
            });
            th.IsBackground = true;
            th.Start();
        }

        void MaybeAutoLoad()
        {
            if (!app.CanLoadMore || app.LoadingMore) return;
            if (app.ScrollPx >= app.MaxScroll - app.RowH * 3) StartLoadMore();
        }

        /// <summary>加载下一页（追加到列表末尾）。</summary>
        void StartLoadMore()
        {
            if (app.LoadingMore) return;
            app.LoadingMore = true;
            Render();
            int pn = pageNum + 1;
            System.Threading.Thread th = new System.Threading.Thread(delegate ()
            {
                try
                {
                    int st; string err;
                    bool personalized = false;
                    string body;
                    if (app.HomeCat == 2) body = Bili.BangumiIndex(1, pn, out st, out err);
                    else if (app.HomeCat == 3) body = Bili.BangumiIndex(2, pn, out st, out err);
                    else if (app.HomeCat == 4) body = Bili.LiveRooms(pn, out st, out err);
                    else body = Bili.HomeFeedPage(pn, out personalized, out st, out err);
                    if (body == null) { Log("more FAIL " + err); moreItems = null; moreReady = true; return; }
                    object root = Json.Parse(body);
                    ArrayList list = (app.HomeCat >= 2) ? Json.A(root, "data.list")
                                   : (personalized ? Json.A(root, "data.item") : Json.A(root, "data.list"));
                    if (list == null || list.Count == 0) { moreItems = null; moreReady = true; return; }
                    ArrayList keep = new ArrayList();
                    for (int i = 0; i < list.Count; i++)
                    {
                        Hashtable it = list[i] as Hashtable;
                        if (it == null) continue;
                        if (app.HomeCat == 2 || app.HomeCat == 3)
                        {
                            keep.Add(new string[] { Json.S(it, "title") ?? "?",
                                (Json.S(it, "index_show") ?? "") + "　" + (Json.S(it, "order") ?? ""),
                                Json.L(it, "season_id").ToString() });
                            continue;
                        }
                        if (app.HomeCat == 4)
                        {
                            keep.Add(new string[] { Json.S(it, "title") ?? "?",
                                Json.S(it, "uname") + "　" + Json.S(it, "area_name") + "　人气 " + Json.L(it, "online"),
                                "LIVE:" + Json.L(it, "roomid") });
                            continue;
                        }
                        string bv = Json.S(it, "bvid");
                        if (bv == null) bv = Json.S(it, "id");
                        if (bv == null || bv.Length == 0 || !bv.StartsWith("BV")) continue;
                        keep.Add(new string[] {
                            Json.S(it, "title"),
                            "UP:" + Json.S(it, "owner.name") + "　"
                                + FmtView(Json.I(it, "stat.view")) + "　"
                                + FmtDur(Json.I(it, "duration")),
                            bv });
                    }
                    if (keep.Count == 0) { moreItems = null; moreReady = true; return; }
                    string[][] items = new string[keep.Count][];
                    for (int i = 0; i < keep.Count; i++) items[i] = (string[])keep[i];
                    pageNum = pn;
                    moreItems = items;
                    moreReady = true;
                    Log("more OK pn=" + pn + " +" + items.Length + (personalized ? " (推荐)" : " (热门)"));
                }
                catch (Exception ex) { Log("more EX " + ex.GetType().Name); moreItems = null; moreReady = true; }
            });
            th.IsBackground = true;
            th.Start();
        }

        /// <summary>打开独立搜索页并聚焦输入框。</summary>
        /// <summary>把首页当前列表存起来（搜索前调用）。</summary>
        void StashHome()
        {
            if (app.Page == 0)
            {
                homeItems = app.Items;
                homeSel = app.Sel;
                homeScroll = app.ScrollPx;
            }
        }

        /// <summary>回首页时恢复推荐列表，而不是留着搜索结果。</summary>
        void RestoreHome()
        {
            if (homeItems != null && homeItems.Length > 0)
            {
                app.SetItems(homeItems);
                app.Sel = homeSel;
                app.ScrollPx = homeScroll;
                app.LoadError = null;
                app.Loading = false;
                app.CanLoadMore = true;
            }
            app.Page = 0;
            Render();
        }

        void OpenSearchPage()
        {
            StashHome();
            NavState s = Navigate(5);
            s.SearchType = app.SearchType;
            app.History = SearchHistory.All();
            HideSearchInput();
            Render();
        }

        /// <summary>把输入框摆到搜索条的位置并显示（系统会自动弹出软键盘）。</summary>

        void ShowSearchInput()
        {
            int bx = app.SearchBoxX + UI.S(1), by = app.SearchBoxY + UI.S(1);
            int bw = app.SearchBoxW - UI.S(2), bh = app.SearchBoxH - UI.S(2);
            searchBox.Bounds = new Rectangle(bx, by, bw, bh);
            searchBox.Text = app.Keyword ?? "";
            searchBox.Visible = true;
            searchBox.BringToFront();
            searchBox.Text = app.Keyword ?? "";
            searchBox.SelectionStart = searchBox.Text.Length;
            searchBox.Focus();
            try { Native.SipShowIM(1); } catch { }
            Log("搜索输入框已显示 SIP=on");
            Render();
        }


        void HideSearchInput()
        {
            if (searchBox != null) searchBox.Visible = false;
            try { Native.SipShowIM(0); } catch { }
            Render();
        }

        void CommitSearch()
        {
            string kw = searchBox == null ? "" : searchBox.Text;
            if (kw != null) kw = kw.Trim();
            if (kw == null || kw.Length == 0) { HideSearchInput(); return; }
            HideSearchInput();
            StartSearch(kw);
        }

        /// <summary>发起搜索（后台线程，结果由 UI tick 应用）。</summary>
        /// <summary>BV 号 12 位、AV 号纯数字，输入就直接进视频。</summary>
        bool TryQuickJump(string kw)
        {
            if (kw == null) return false;
            string t = kw.Trim();
            if (t.Length == 12 && (t.StartsWith("BV") || t.StartsWith("bv")))
            {
                string bv = "BV" + t.Substring(2);
                History.Add(bv, bv);
                OpenDetail(bv);
                Log("直达 BV " + bv);
                return true;
            }
            string low = t.ToLower();
            if (low.StartsWith("av") && low.Length > 2)
            {
                string num = low.Substring(2);
                bool digits = true;
                for (int i = 0; i < num.Length; i++) if (num[i] < '0' || num[i] > '9') { digits = false; break; }
                if (digits)
                {
                    History.Add("av" + num, "av" + num);
                    OpenDetail("av" + num);
                    Log("直达 AV " + num);
                    return true;
                }
            }
            return false;
        }

        void StartSearch(string kw)
        {
            if (TryQuickJump(kw)) return;
            StashHome();
            searchWord = kw;
            app.Keyword = kw;
            SearchHistory.Add(kw);
            app.History = SearchHistory.All();
            NavState rs = Navigate(4);
            rs.Arg = kw;
            rs.SearchType = app.SearchType;
            app.Sel = 0;
            app.ScrollPx = 0;
            HideSearchInput();
            app.Loading = true;
            app.LoadError = null;
            searchMinUntil = Environment.TickCount + 500;
            app.SetItems(new string[0][]);      // 立刻清空，避免显示上一次的结果
            app.Sel = -1;
            app.ScrollPx = 0;
            searchReady = false;
            int gen = ++searchGen;
            Render();
            Log("搜索 " + kw);

            System.Threading.Thread th = new System.Threading.Thread(delegate ()
            {
                try
                {
                    int st; string err;
                    string body = Bili.Search(kw, 1, app.SearchType, out st, out err);
                    if (body == null) { if (gen == searchGen) { searchErr = err ?? "请求失败"; searchReady = true; } return; }
                    object root = Json.Parse(body);
                    ArrayList list = Json.A(root, "data.result");
                    if (list == null || list.Count == 0)
                    {
                        if (gen != searchGen) return;
                        searchItems = new string[0][];
                        searchErr = null;
                        searchReady = true;
                        Log("搜索无结果");
                        return;
                    }
                    int type = app.SearchType;
                    string[][] items = new string[list.Count][];
                    for (int i = 0; i < list.Count; i++)
                    {
                        Hashtable it = list[i] as Hashtable;
                        if (it == null) { items[i] = new string[] { "?", "", "" }; continue; }
                        string title = CleanHtml(Json.S(it, "title"));
                        string meta, id = "";
                        if (type == 0)
                        {
                            string dur = Json.S(it, "duration");
                            meta = "UP:" + (Json.S(it, "author") ?? "?")
                                 + "　" + FmtView((int)Json.L(it, "play"))
                                 + (dur != null && dur.Length > 0 ? "　" + dur : "");
                            id = Json.S(it, "bvid") ?? "";
                        }
                        else if (type == 1 || type == 2)
                        {
                            string score = Json.S(it, "media_score.score");
                            meta = (Json.S(it, "season_type_name") ?? "")
                                 + (score != null ? "　评分 " + score : "")
                                 + (Json.S(it, "eps.size") != null ? "" : "");
                        }
                        else if (type == 3)
                        {
                            meta = "主播:" + (Json.S(it, "uname") ?? "?")
                                 + "　人气 " + FmtView((int)Json.L(it, "online"));
                        }
                        else
                        {
                            title = CleanHtml(Json.S(it, "uname")) ?? "?";
                            meta = "粉丝 " + FmtView((int)Json.L(it, "fans"))
                                 + "　投稿 " + FmtView((int)Json.L(it, "videos"));
                        }
                        items[i] = new string[] { title, meta, id };
                    }
                    if (gen != searchGen) return;        // 已经有更新的搜索了，丢弃
                    NavState top = Nav.Top;
                    if (top != null && top.Kind == 4) { top.Items = items; top.Arg = kw; top.SearchType = app.SearchType; }
                    searchItems = items;
                    searchErr = null;
                    searchReady = true;
                    Log("搜索 OK " + items.Length + " 条");
                }
                catch (Exception ex) { if (gen == searchGen) { searchErr = ex.GetType().Name; searchReady = true; } Log("搜索 EX " + ex.Message); }
            });
            th.IsBackground = true;
            th.Start();
        }

        /// <summary>搜索结果标题里带 &lt;em&gt; 高亮标签和 HTML 实体，清掉。</summary>
        static string CleanHtml(string s)
        {
            if (s == null) return "?";
            s = s.Replace("<em class=\"keyword\">", "").Replace("</em>", "");
            s = s.Replace("<em>", "").Replace("</em>", "");
            s = s.Replace("&amp;", "&").Replace("&lt;", "<").Replace("&gt;", ">")
                 .Replace("&quot;", "\"").Replace("&#39;", "'").Replace("&nbsp;", " ");
            return s;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (app.Page == 0 || app.Page == 4)
            {
                if (e.KeyCode == Keys.Up) { if (app.Sel > 0) { app.Sel--; app.EnsureVisible(); Render(); } }
                else if (e.KeyCode == Keys.Down)
                {
                    if (app.Sel < app.Items.Length - 1) { app.Sel++; app.EnsureVisible(); Render(); }
                }
                else if (e.KeyCode == Keys.Enter)
                {
                    app.BeginDetail();
                    Render();
                    OpenDetail(app.Items[app.Sel].Length > 2 ? app.Items[app.Sel][2] : null);
                }
                else if (e.KeyCode == Keys.Escape) RequestExit();
            }
            else if (app.Page == 1)
            {
                if (e.KeyCode == Keys.Up) { if (app.SelP > 0) { app.SelP--; Render(); } }
                else if (e.KeyCode == Keys.Down) { if (app.SelP < 2) { app.SelP++; Render(); } }
                else if (e.KeyCode == Keys.Escape) { GoBack(); }
            }
        }
    }

    static class Program
    {
        [MTAThread]
        static void Main()
        {
            Application.Run(new MainForm());
        }
    }
}
