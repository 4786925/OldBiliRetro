using System;
using System.Collections;
using System.IO;

namespace OldBiliRetro
{
    /// <summary>
    /// 搜索历史：纯文本一行一个，最新的在最前，最多 20 条。
    /// 存在 data\search.txt（便携，不写注册表）。
    /// </summary>
    static class SearchHistory
    {
        public const int Max = 20;
        static string file;
        static ArrayList items = new ArrayList();

        public static void Load(string dataDir)
        {
            file = dataDir + "\\search.txt";
            items.Clear();
            try
            {
                if (File.Exists(file))
                {
                    // CF 没有 File.ReadAllLines，自己读
                    using (StreamReader r = new StreamReader(file, System.Text.Encoding.UTF8))
                    {
                        string line;
                        while ((line = r.ReadLine()) != null && items.Count < Max)
                        {
                            string s = line.Trim();
                            if (s.Length == 0) continue;
                            if (!items.Contains(s)) items.Add(s);
                        }
                    }
                }
            }
            catch { }
        }

        public static string[] All()
        {
            string[] a = new string[items.Count];
            items.CopyTo(a);
            return a;
        }

        public static void Add(string word)
        {
            if (word == null) return;
            word = word.Trim();
            if (word.Length == 0) return;
            items.Remove(word);              // 已存在就提到最前
            items.Insert(0, word);
            while (items.Count > Max) items.RemoveAt(items.Count - 1);
            Save();
        }

        public static void Remove(string word)
        {
            if (word == null) return;
            items.Remove(word);
            Save();
        }

        public static void Clear()
        {
            items.Clear();
            Save();
        }

        static void Save()
        {
            try
            {
                if (file == null) return;
                using (StreamWriter w = new StreamWriter(file, false, System.Text.Encoding.UTF8))
                {
                    for (int i = 0; i < items.Count; i++) w.WriteLine((string)items[i]);
                }
            }
            catch { }
        }
    }
}
