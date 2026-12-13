using System;
using System.Collections;
using System.IO;

namespace OldBiliRetro
{
    /// <summary>设置项：存在 data\settings.ini，跟着卡走，不写注册表。</summary>
    public static class Settings
    {
        static Hashtable kv = new Hashtable();
        public static string Dir;
        public static string LastError;

        public static void Load(string dir)
        {
            Dir = dir;
            kv.Clear();
            try
            {
                string f = Path.Combine(dir, "settings.ini");
                if (!File.Exists(f)) return;
                string text;
                using (StreamReader r = new StreamReader(f)) text = r.ReadToEnd();
                string[] lines = text.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    string l = lines[i].Trim();              // 关键：Windows 换行会留 \r
                    int eq = l.IndexOf('=');
                    if (eq > 0) kv[l.Substring(0, eq).Trim()] = l.Substring(eq + 1).Trim();
                }
            }
            catch (Exception e) { LastError = e.GetType().Name; }
        }

        public static void Save()
        {
            try
            {
                if (Dir == null) return;
                if (!Directory.Exists(Dir)) Directory.CreateDirectory(Dir);
                using (StreamWriter w = new StreamWriter(Path.Combine(Dir, "settings.ini"), false))
                {
                    foreach (DictionaryEntry e in kv) w.WriteLine(e.Key + "=" + e.Value);
                }
            }
            catch (Exception e) { LastError = e.GetType().Name; }
        }

        public static int GetInt(string key, int def)
        {
            object v = kv[key];
            if (v == null) return def;
            string s = v.ToString().Trim();
            int r = 0, digits = 0;
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] < '0' || s[i] > '9') break;         // 取到非数字就停，不整体作废
                r = r * 10 + (s[i] - '0');
                digits++;
            }
            return digits > 0 ? r : def;
        }

        public static void SetInt(string key, int v) { kv[key] = v.ToString(); Save(); }

        // ---------- 具体设置项
        /// <summary>期望清晰度：16=360P 32=480P 64=720P 80=1080P（未登录会被服务器降级）</summary>
        public static int Quality { get { return GetInt("qn", 16); } set { SetInt("qn", value); } }

        /// <summary>缓存的外部播放器完整路径（避免每次播放都扫 Program Files）。</summary>
        public static string PlayerExe
        {
            get { object v = kv["player_exe"]; return v == null ? null : v.ToString(); }
            set { kv["player_exe"] = value; Save(); }
        }
        public static bool SignedIn { get { return Session.Get("SESSDATA") != null; } }
        public static bool LowMem { get { return GetInt("low_mem", 0) != 0; } set { SetInt("low_mem", value ? 1 : 0); } }
        /// <summary>屏幕诊断标记（适配不同分辨率时用），默认关闭。</summary>
        public static bool DebugOverlay { get { return GetInt("debug_overlay", 0) != 0; } set { SetInt("debug_overlay", value ? 1 : 0); } }
        public static bool Danmaku { get { return GetInt("danmaku", 1) != 0; } set { SetInt("danmaku", value ? 1 : 0); } }
        public static int PlayMode { get { return GetInt("play_mode", 0); } set { SetInt("play_mode", value); } }  // 0=内置实验 1=下载后播 2=边下边播

        /// <summary>缓存上限 MB，0 = 不限制</summary>
        public static int CacheMB { get { return GetInt("cache_mb", 500); } set { SetInt("cache_mb", value); } }

        /// <summary>退出软件前是否需要二次确认（防误触）</summary>
        public static bool ExitConfirm { get { return GetInt("exit_confirm", 1) != 0; } set { SetInt("exit_confirm", value ? 1 : 0); } }

        /// <summary>是否自动清理缓存</summary>
        public static bool AutoClean { get { return GetInt("autoclean", 1) != 0; } set { SetInt("autoclean", value ? 1 : 0); } }
    }

    /// <summary>视频缓存目录管理。</summary>
    public static class Cache
    {
        public static long SizeBytes(string dir)
        {
            try
            {
                if (!Directory.Exists(dir)) return 0;
                long sum = 0;
                foreach (string f in Directory.GetFiles(dir, "*.mp4")) sum += new FileInfo(f).Length;
                return sum;
            }
            catch { return 0; }
        }

        public static int Count(string dir)
        {
            try { return Directory.Exists(dir) ? Directory.GetFiles(dir, "*.mp4").Length : 0; }
            catch { return 0; }
        }

        /// <summary>超过上限就从最旧的开始删，返回删掉的个数。</summary>
        public static int Clean(string dir, int limitMB)
        {
            if (limitMB <= 0) return 0;
            try
            {
                if (!Directory.Exists(dir)) return 0;
                long limit = (long)limitMB * 1024 * 1024;
                string[] files = Directory.GetFiles(dir, "*.mp4");
                if (files.Length == 0) return 0;

                // 按写入时间升序（最旧的先删）
                Array.Sort(files, delegate (string a, string b)
                {
                    return File.GetLastWriteTime(a).CompareTo(File.GetLastWriteTime(b));
                });

                long total = 0;
                for (int i = 0; i < files.Length; i++) total += new FileInfo(files[i]).Length;

                int deleted = 0;
                for (int i = 0; i < files.Length && total > limit; i++)
                {
                    long len = new FileInfo(files[i]).Length;
                    try { File.Delete(files[i]); total -= len; deleted++; } catch { }
                }
                return deleted;
            }
            catch { return 0; }
        }

        /// <summary>删掉除 keep 之外的全部缓存。</summary>
        public static int CleanAll(string dir, string keep)
        {
            try
            {
                if (!Directory.Exists(dir)) return 0;
                int n = 0;
                foreach (string f in Directory.GetFiles(dir, "*.mp4"))
                    if (keep == null || f != keep) { try { File.Delete(f); n++; } catch { } }
                return n;
            }
            catch { return 0; }
        }
    }
}
