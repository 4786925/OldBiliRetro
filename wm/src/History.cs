using System;
using System.Collections;
using System.IO;

namespace OldBiliRetro
{
    /// <summary>
    /// 本地观看记录：data\history.txt，一行一条 `bvid\t标题`。
    /// 最新的在最前，最多 100 条。便携、不写注册表。
    /// </summary>
    static class History
    {
        public const int Max = 100;
        static string file;
        static ArrayList ids = new ArrayList();
        static ArrayList titles = new ArrayList();

        public static void Load(string dataDir)
        {
            file = dataDir + "\\history.txt";
            ids.Clear(); titles.Clear();
            try
            {
                if (File.Exists(file))
                {
                    using (StreamReader r = new StreamReader(file, System.Text.Encoding.UTF8))
                    {
                        string line;
                        while ((line = r.ReadLine()) != null && ids.Count < Max)
                        {
                            line = line.Trim();
                            if (line.Length == 0) continue;
                            int t = line.IndexOf('\t');
                            if (t <= 0) continue;
                            ids.Add(line.Substring(0, t));
                            titles.Add(line.Substring(t + 1));
                        }
                    }
                }
            }
            catch { }
        }

        public static int Count { get { return ids.Count; } }

        public static string IdAt(int i) { return i >= 0 && i < ids.Count ? (string)ids[i] : null; }
        public static string TitleAt(int i) { return i >= 0 && i < titles.Count ? (string)titles[i] : null; }

        public static string[] Ids()
        {
            string[] a = new string[ids.Count];
            ids.CopyTo(a);
            return a;
        }

        public static string[] Titles()
        {
            string[] a = new string[titles.Count];
            titles.CopyTo(a);
            return a;
        }

        public static void Add(string bvid, string title)
        {
            if (bvid == null || bvid.Length == 0) return;
            int idx = ids.IndexOf(bvid);
            if (idx >= 0) { ids.RemoveAt(idx); titles.RemoveAt(idx); }   // 已看过就提到最前
            ids.Insert(0, bvid);
            titles.Insert(0, title == null ? "?" : title);
            while (ids.Count > Max) { ids.RemoveAt(ids.Count - 1); titles.RemoveAt(titles.Count - 1); }
            Save();
        }

        public static void RemoveAt(int i)
        {
            if (i < 0 || i >= ids.Count) return;
            ids.RemoveAt(i); titles.RemoveAt(i);
            Save();
        }

        public static void Clear()
        {
            ids.Clear(); titles.Clear();
            Save();
        }

        static void Save()
        {
            try
            {
                if (file == null) return;
                using (StreamWriter w = new StreamWriter(file, false, System.Text.Encoding.UTF8))
                {
                    for (int i = 0; i < ids.Count; i++)
                        w.WriteLine((string)ids[i] + "\t" + (string)titles[i]);
                }
            }
            catch { }
        }
    }
}
