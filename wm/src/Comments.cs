using System;
using System.Collections;

namespace OldBiliRetro
{
    /// <summary>一条评论（含楼中楼信息）。</summary>
    public class CommentItem
    {
        public string Rpid;        // 评论 id（点赞/回复要用）
        public string Mid;
        public string Uname;
        public int Level;          // 用户等级
        public bool IsUp;          // 是否 UP 主
        public string Message;
        public string Like;        // 已格式化的赞数
        public long LikeRaw;
        public string TimeText;    // "3小时前" / "10月4日" / "2022年11月8日"
        public string Ip;          // "上海" 或空
        public int ReplyCount;     // 楼中楼条数
        public bool Liked;
    }

    /// <summary>把 B站的时间/IP 字段转成给人看的样子。</summary>
    static class CommentFmt
    {
        /// <summary>unix 秒 → 相对时间。</summary>
        public static string Time(long ctimeSec)
        {
            if (ctimeSec <= 0) return "";
            DateTime t = new DateTime(1970, 1, 1).AddSeconds(ctimeSec).ToLocalTime();
            TimeSpan d = DateTime.Now - t;
            if (d.TotalMinutes < 1) return "刚刚";
            if (d.TotalMinutes < 60) return (int)d.TotalMinutes + "分钟前";
            if (d.TotalHours < 24) return (int)d.TotalHours + "小时前";
            if (d.TotalDays < 2) return "昨天";
            if (t.Year == DateTime.Now.Year) return t.Month + "月" + t.Day + "日";
            return t.Year + "年" + t.Month + "月" + t.Day + "日";
        }

        /// <summary>reply_control.location 形如 "IP属地：上海"。</summary>
        public static string IpFrom(string location)
        {
            if (location == null) return "";
            int i = location.IndexOf('：');
            if (i < 0) i = location.IndexOf(':');
            string s = i >= 0 ? location.Substring(i + 1) : location;
            return s.Trim();
        }

        public static string View(long n)
        {
            if (n >= 100000000) return (n / 100000000) + "亿";
            if (n >= 10000) return (n / 10000) + "万";
            return n.ToString();
        }

        /// <summary>"3小时前 21条回复" 这种合并文本。</summary>
        public static string Meta(CommentItem c)
        {
            string s = c.TimeText;
            if (c.Ip != null && c.Ip.Length > 0) s += " · " + c.Ip;
            if (c.ReplyCount > 0) s += "   " + c.ReplyCount + "条回复";
            return s;
        }
    }
}
