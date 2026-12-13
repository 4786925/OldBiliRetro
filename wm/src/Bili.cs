using System;
using System.Text;
using OldBiliRetro.Crypto;

namespace OldBiliRetro
{
    /// <summary>
    /// B 站接口层。所有请求都走自研 TLS，登录态/指纹存在设备（DPAPI 加密）。
    /// </summary>
    public static class Bili
    {
        public const string Host = "api.bilibili.com";

        /// <summary>匿名请求也要 buvid3，否则容易被风控（-352）。</summary>
        public static bool EnsureBuvid(out string err)
        {
            err = null;
            string cur = Session.Get("buvid3");
            if (cur != null && cur.Length > 10) return true;

            int st;
            string e;
            string body = TlsHttp.Get(Host, "/x/frontend/finger/spi", out st, out e);
            if (body == null) { err = "spi: " + e; return false; }

            object o = Json.Parse(body);
            string b3 = Json.S(o, "data.b_3");
            string b4 = Json.S(o, "data.b_4");
            if (b3 == null) { err = "spi 没有 b_3"; return false; }

            Session.Set("buvid3", b3);
            if (b4 != null) Session.Set("buvid4", b4);
            return true;
        }

        /// <summary>风控命中时清掉指纹，下次重新抓。</summary>
        public static void InvalidateBuvid()
        {
            Session.Set("buvid3", "");
            Session.Set("buvid4", "");
        }

        static long NowSec()
        {
            return (DateTime.UtcNow.Ticks - 621355968000000000L) / TimeSpan.TicksPerSecond;
        }

        static string Hex(int n, bool upper)
        {
            byte[] b = new byte[n];
            new System.Security.Cryptography.RNGCryptoServiceProvider().GetBytes(b);
            string digits = upper ? "0123456789ABCDEF" : "0123456789abcdef";
            StringBuilder sb = new StringBuilder(n);
            for (int i = 0; i < n; i++) sb.Append(digits[b[i] & 0x0F]);
            return sb.ToString();
        }

        /// <summary>_uuid 和 buvid_fp 每台设备固定一次（存设备会话里）。</summary>
        static void EnsureFingerprint()
        {
            if (Session.Get("_uuid") == null || Session.Get("_uuid").Length < 20)
            {
                StringBuilder u = new StringBuilder();
                int[] groups = { 8, 4, 4, 4, 12 };
                for (int g = 0; g < groups.Length; g++)
                {
                    u.Append(Hex(groups[g], true));
                    if (g < groups.Length - 1) u.Append('-');
                }
                u.Append((DateTime.Now.Millisecond % 100000).ToString("D5")).Append("infoc");
                Session.Set("_uuid", u.ToString());
            }
            if (Session.Get("buvid_fp") == null || Session.Get("buvid_fp").Length < 16)
                Session.Set("buvid_fp", Hex(32, false));
        }

        /// <summary>完整的浏览器指纹 Cookie：风控校验的是这一整套，只有 buvid3 不够。</summary>
        public static string Cookie()
        {
            EnsureFingerprint();
            StringBuilder sb = new StringBuilder();

            string b3 = Session.Get("buvid3");
            string b4 = Session.Get("buvid4");
            if (b3 != null && b3.Length > 0) sb.Append("buvid3=").Append(b3).Append("; ");
            if (b4 != null && b4.Length > 0) sb.Append("buvid4=").Append(b4).Append("; ");

            sb.Append("b_nut=").Append(NowSec().ToString()).Append("; ");
            sb.Append("b_lsid=").Append(Hex(8, false)).Append('_')
              .Append(((long)(DateTime.UtcNow.Ticks / TimeSpan.TicksPerMillisecond)).ToString("X"))
              .Append("; ");
            sb.Append("_uuid=").Append(Session.Get("_uuid")).Append("; ");
            sb.Append("buvid_fp=").Append(Session.Get("buvid_fp")).Append("; ");
            sb.Append("PVID=1; ");
            string sess = Session.Get("SESSDATA");
            if (sess != null && sess.Length > 0) sb.Append("SESSDATA=").Append(sess).Append("; ");
            string jct = Session.Get("bili_jct");
            if (jct != null && jct.Length > 0) sb.Append("bili_jct=").Append(jct).Append("; ");
            string uid = Session.Get("DedeUserID");
            if (uid != null && uid.Length > 0) sb.Append("DedeUserID=").Append(uid).Append("; ");
            sb.Append("browser_resolution=1280-720");
            return sb.ToString();
        }

        /// <summary>取播放地址（单流 MP4）。必须带 WBI 签名，否则 -412。</summary>
        public static string PlayUrl(string bvid, string cid, int qn, out int status, out string err)
        {
            status = 0;
            err = null;
            if (!Wbi.EnsureKeys()) { err = "WBI: " + Wbi.LastError; return null; }

            System.Collections.Hashtable q = new System.Collections.Hashtable();
            q["bvid"] = bvid;
            q["cid"] = cid;
            q["qn"] = qn.ToString();
            q["fnval"] = "1";
            q["fnver"] = "0";
            q["fourk"] = "1";
            q["platform"] = "pc";
            // 下面几个是 Gaïa 风控的规避参数，缺了会被 -412
            q["voice_balance"] = "1";
            q["gaia_source"] = "pre-load";
            q["isGaiaAvoided"] = "true";

            string path = Wbi.Sign("/x/player/wbi/playurl", q);
            if (path == null) { err = "签名失败: " + Wbi.LastError; return null; }

            TlsHttp.cookie = Cookie();
            TlsHttp.referer = "https://www.bilibili.com/video/" + bvid;
            try { return TlsHttp.Get(Host, path, out status, out err); }
            finally { TlsHttp.referer = null; }
        }

        /// <summary>搜索类型对应的 search_type 参数。</summary>
        public static readonly string[] SearchTypes =
        {
            "video", "media_bangumi", "media_ft", "live_room", "bili_user"
        };

        /// <summary>按类型搜索。type: 0视频 1番剧 2影视 3直播 4用户。</summary>
        public static string Search(string keyword, int page, int type, out int status, out string err)
        {
            if (type < 0 || type >= SearchTypes.Length) type = 0;
            return SearchRaw(keyword, page, SearchTypes[type], out status, out err);
        }

        static string SearchRaw(string keyword, int page, string searchType, out int status, out string err)
        {
            status = 0;
            err = null;
            if (!Wbi.EnsureKeys()) { err = "WBI: " + Wbi.LastError; return null; }

            System.Collections.Hashtable q = new System.Collections.Hashtable();
            q["search_type"] = searchType;
            q["keyword"] = keyword;
            q["page"] = page.ToString();
            q["page_size"] = "20";

            string path = Wbi.Sign("/x/web-interface/wbi/search/type", q);
            if (path == null) { err = "签名失败: " + Wbi.LastError; return null; }

            TlsHttp.cookie = Cookie();
            TlsHttp.referer = "https://search.bilibili.com/";
            try { return TlsHttp.Get(Host, path, out status, out err); }
            finally { TlsHttp.referer = null; }
        }

        /// <summary>
        /// 首页推荐流（参数完全照 Android 版 HomeApi.getRecommend）。
        /// 未登录或接口失败时退回热门。
        /// </summary>
        public static string HomeFeedPage(int page, out bool personalized, out int status, out string err)
        {
            personalized = false;
            status = 0;
            err = null;

            if (Session.Get("SESSDATA") != null && Wbi.EnsureKeys())
            {
                System.Random rnd = new System.Random();
                long uniqId = (long)(rnd.NextDouble() * 200000000000.0) + 1300000000000L;
                System.Collections.Hashtable q = new System.Collections.Hashtable();
                q["web_location"] = "1430650";
                q["feed_version"] = "V8";
                q["homepage_ver"] = "1";
                q["uniq_id"] = uniqId.ToString();
                q["screen"] = "1100-2056";
                q["fresh_idx"] = page.ToString();
                q["fresh_idx_1h"] = page.ToString();
                q["brush"] = page.ToString();
                q["fetch_row"] = ((page - 1) * 20).ToString();
                string path = Wbi.Sign("/x/web-interface/wbi/index/top/feed/rcmd", q);
                if (path != null)
                {
                    TlsHttp.cookie = Cookie();
                    TlsHttp.referer = "https://www.bilibili.com/";
                    string body = TlsHttp.Get(Host, path, out status, out err);
                    if (body != null)
                    {
                        object root = Json.Parse(body);
                        if (Json.I(root, "code") == 0 && Json.A(root, "data.item") != null)
                        {
                            personalized = true;
                            return body;
                        }
                        TlsHttp.Log("推荐流不可用 code=" + Json.I(root, "code") + "，退回热门");
                    }
                }
            }
            return Get("/x/web-interface/popular?ps=20&pn=" + page, out status, out err);
        }

        /// <summary>首页第一页。</summary>
        public static string HomeFeed(out bool personalized, out int status, out string err)
        {
            return HomeFeedPage(1, out personalized, out status, out err);
        }

        /// <summary>番剧/影视索引（seasonType 1=番剧 2=影视），照 Android BangumiApi。</summary>
        public static string BangumiIndex(int seasonType, int page, out int status, out string err)
        {
            string path = "/pgc/season/index/result?season_version=-1&area=-1&is_finish=-1"
                        + "&copyright=-1&season_status=-1&season_month=-1&year=-1&style_id=-1"
                        + "&order=3&st=1&sort=0&page=" + page + "&season_type=" + seasonType
                        + "&pagesize=20&type=1";
            return Get(path, out status, out err);
        }

        /// <summary>直播推荐列表，照 Android LiveApi.getRoomList。</summary>
        public static string LiveRooms(int page, out int status, out string err)
        {
            TlsHttp.cookie = Cookie();
            TlsHttp.referer = "https://live.bilibili.com/";
            string body = TlsHttp.Get("api.live.bilibili.com",
                "/xlive/web-ucenter/v1/xfetter/GetWebList?platform=web&parent_area_id=&area_id=&sort_type=online&page=" + page,
                out status, out err);
            TlsHttp.referer = null;
            return body;
        }

        /// <summary>某人点赞过的视频（照 Android UserApi.getLikedVideos）。</summary>
        public static string UserLiked(long mid, int page, out int status, out string err)
        {
            TlsHttp.cookie = Cookie();
            TlsHttp.referer = "https://space.bilibili.com/" + mid + "/likes";
            string body = TlsHttp.Get(Host, "/x/space/like/video?vmid=" + mid + "&pn=" + page + "&ps=20",
                                      out status, out err);
            TlsHttp.referer = null;
            return body;
        }

        /// <summary>某人的收藏夹列表（照 Android FavoriteApi.getFolders）。</summary>
        public static string FavFolders(long mid, out int status, out string err)
        {
            return FavFolders(mid, null, out status, out err);
        }

        /// <summary>收藏夹列表；带 rid（视频 aid）时每项会含 fav_state（是否已收藏）。</summary>
        public static string FavFolders(long mid, string aidForState, out int status, out string err)
        {
            TlsHttp.cookie = Cookie();
            TlsHttp.referer = "https://www.bilibili.com/";
            string path = "/x/v3/fav/folder/created/list-all?up_mid=" + mid;
            if (aidForState != null && aidForState.Length > 0) path += "&rid=" + aidForState + "&type=2";
            string body = TlsHttp.Get(Host, path, out status, out err);
            TlsHttp.referer = null;
            return body;
        }

        /// <summary>在某个收藏夹里按标题搜（用来判断视频是否已收藏）。</summary>
        public static string FavSearch(string mediaId, string keyword, out int status, out string err)
        {
            TlsHttp.cookie = Cookie();
            TlsHttp.referer = "https://www.bilibili.com/";
            string body = TlsHttp.Get(Host, "/x/v3/fav/resource/list?media_id=" + mediaId
                + "&pn=1&ps=20&keyword=" + Uri.EscapeDataString(keyword ?? "") + "&order=mtime&type=0&tid=0&platform=web",
                out status, out err);
            TlsHttp.referer = null;
            return body;
        }

        /// <summary>收藏夹内容（照 Android FavoriteApi.getFolderVideos）。</summary>
        public static string FavItems(long mediaId, int page, out int status, out string err)
        {
            TlsHttp.cookie = Cookie();
            TlsHttp.referer = "https://www.bilibili.com/";
            string body = TlsHttp.Get(Host, "/x/v3/fav/resource/list?media_id=" + mediaId
                + "&pn=" + page + "&ps=20&keyword=&order=mtime&type=0&tid=0&platform=web",
                out status, out err);
            TlsHttp.referer = null;
            return body;
        }

        /// <summary>在线观看历史（照 Android HistoryApi.getHistory）。max/viewAt 为 0 表示第一页。</summary>
        public static string HistoryCursor(long max, long viewAt, out int status, out string err)
        {
            TlsHttp.cookie = Cookie();
            TlsHttp.referer = "https://www.bilibili.com/";
            string path = "/x/web-interface/history/cursor?type=archive&ps=20&platform=pc";
            if (max > 0) path += "&max=" + max + "&view_at=" + viewAt;
            string body = TlsHttp.Get(Host, path, out status, out err);
            TlsHttp.referer = null;
            return body;
        }

        /// <summary>硬币余额（-1 = 查询失败）。</summary>
        public static long CoinBalance()
        {
            int st; string err;
            string body = Nav(out st, out err);
            if (body == null) return -1;
            object root = Json.Parse(body);
            System.Collections.Hashtable d = Json.Get(root, "data") as System.Collections.Hashtable;
            if (d == null) return -1;
            return Json.L(d, "money");
        }

        /// <summary>视频点赞（like=false 取消）。照 Android InteractionApi.like。</summary>
        public static string ArchiveLike(string aid, bool like, out int status, out string err)
        {
            string csrf = Session.Get("bili_jct");
            if (csrf == null || csrf.Length == 0) { status = 0; err = "未登录"; return null; }
            TlsHttp.cookie = Cookie();
            TlsHttp.referer = "https://www.bilibili.com/";
            string form = "aid=" + aid + "&like=" + (like ? 1 : 2) + "&csrf=" + csrf;
            return TlsHttp.Post(Host, "/x/web-interface/archive/like", form, out status, out err);
        }

        /// <summary>是否已点赞（需要登录）。</summary>
        public static string ArchiveHasLike(string aid)
        {
            int st; string err;
            TlsHttp.cookie = Cookie();
            TlsHttp.referer = "https://www.bilibili.com/";
            return TlsHttp.Get(Host, "/x/web-interface/archive/has/like?aid=" + aid, out st, out err);
        }

        /// <summary>投币（count 1 或 2）。照 Android InteractionApi.coin。</summary>
        public static string ArchiveCoin(string aid, int count, out int status, out string err)
        {
            string csrf = Session.Get("bili_jct");
            if (csrf == null || csrf.Length == 0) { status = 0; err = "未登录"; return null; }
            TlsHttp.cookie = Cookie();
            TlsHttp.referer = "https://www.bilibili.com/";
            string form = "aid=" + aid + "&multiply=" + count
                        + "&select_like=0&cross_domain=true&csrf=" + csrf;
            return TlsHttp.Post(Host, "/x/web-interface/coin/add", form, out status, out err);
        }

        /// <summary>查询某个视频已被收进哪些收藏夹（老接口，字段 list[].id）。</summary>
        public static string FavFavoured(string aid)
        {
            int st; string err;
            TlsHttp.cookie = Cookie();
            TlsHttp.referer = "https://www.bilibili.com/";
            string body = TlsHttp.Get(Host, "/x/v2/fav/video/favoured?aid=" + aid + "&platform=web", out st, out err);
            TlsHttp.Log("favoured 状态=" + st + " 长度=" + (body == null ? -1 : body.Length));
            TlsHttp.referer = null;
            return body;
        }

        /// <summary>收藏到指定收藏夹（add=false 取消）。照 Android FavoriteApi.setFav。</summary>
        public static string FavDeal(string aid, string folderId, bool add, out int status, out string err)
        {
            string csrf = Session.Get("bili_jct");
            if (csrf == null || csrf.Length == 0) { status = 0; err = "未登录"; return null; }
            TlsHttp.cookie = Cookie();
            TlsHttp.referer = "https://www.bilibili.com/";
            string form = "rid=" + aid + "&type=2"
                        + "&add_media_ids=" + (add ? folderId : "")
                        + "&del_media_ids=" + (add ? "" : folderId)
                        + "&platform=web&eab_x=2&ramval=0&ga=1&gaia_source=pre-load"
                        + "&csrf=" + csrf;
            return TlsHttp.Post(Host, "/x/v3/fav/resource/deal", form, out status, out err);
        }

        /// <summary>评论点赞（action: 1=赞 0=取消）。</summary>
        public static string CommentLike(string oid, string rpid, int action, out int status, out string err)
        {
            string csrf = Session.Get("bili_jct");
            if (csrf == null || csrf.Length == 0) { status = 0; err = "未登录"; return null; }
            TlsHttp.cookie = Cookie();
            TlsHttp.referer = "https://www.bilibili.com/";
            string form = "oid=" + oid + "&type=1&rpid=" + rpid + "&action=" + action + "&csrf=" + csrf;
            return TlsHttp.Post(Host, "/x/v2/reply/action", form, out status, out err);
        }

        /// <summary>发表评论（parent 为根评论时是楼中楼）。</summary>
        public static string CommentAdd(string oid, string message, string root, string parent,
                                        out int status, out string err)
        {
            string csrf = Session.Get("bili_jct");
            if (csrf == null || csrf.Length == 0) { status = 0; err = "未登录"; return null; }
            TlsHttp.cookie = Cookie();
            TlsHttp.referer = "https://www.bilibili.com/";
            string form = "oid=" + oid + "&type=1&plat=1&message=" + Uri.EscapeDataString(message ?? "");
            if (root != null && root.Length > 0) form += "&root=" + root + "&parent=" + parent;
            form += "&csrf=" + csrf;
            return TlsHttp.Post(Host, "/x/v2/reply/add", form, out status, out err);
        }

        /// <summary>当前登录信息（昵称/UID/硬币/等级）。未登录时 isLogin=false。</summary>
        public static string Nav(out int status, out string err)
        {
            return Get("/x/web-interface/nav", out status, out err);
        }

        /// <summary>登录相关接口在 passport.bilibili.com，不在 api 域名下。</summary>
        public static string Passport(string path, out int status, out string err)
        {
            TlsHttp.cookie = Cookie();
            TlsHttp.referer = "https://passport.bilibili.com/";
            try { return TlsHttp.Get("passport.bilibili.com", path, out status, out err); }
            finally { TlsHttp.referer = null; }
        }

        /// <summary>GET 一个 api 路径，自动带上 Cookie。</summary>
        public static string Get(string path, out int status, out string err)
        {
            // 无线网下偶发连不上，重试几次（每次都是完整握手，所以只重试两次）
            status = 0;
            err = null;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                TlsHttp.cookie = Cookie();
                string body = TlsHttp.Get(Host, path, out status, out err);
                if (body != null) return body;
                TlsHttp.Log("第 " + (attempt + 1) + " 次失败：" + err);
                if (attempt < 2) System.Threading.Thread.Sleep(600);
            }
            return null;
        }
    }
}
