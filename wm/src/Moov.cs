using System;
using System.IO;

namespace OldBiliRetro
{
    /// <summary>
    /// 判断 MP4 的 moov（索引）是否已经下载到本地。
    /// moov 在文件尾部时，文件没下完就开播必然失败 —— 提前开播前用它把一下关。
    /// </summary>
    public static class MOOV
    {
        public static bool Has(string file, long downloaded)
        {
            try
            {
                if (downloaded <= 16) return false;
                long scan = Math.Min(downloaded, 4L * 1024 * 1024);   // 只扫前 4MB
                using (FileStream fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    byte[] buf = new byte[scan];
                    int n = fs.Read(buf, 0, (int)scan);
                    if (n < 16) return false;

                    // MP4 是 [4字节大小][4字节类型] 的盒子序列，按顺序走
                    int pos = 0;
                    int guard = 0;
                    while (pos + 8 <= n && guard++ < 64)
                    {
                        long size = ((long)buf[pos] << 24) | ((long)buf[pos + 1] << 16)
                                  | ((long)buf[pos + 2] << 8) | buf[pos + 3];
                        string type = "" + (char)buf[pos + 4] + (char)buf[pos + 5]
                                          + (char)buf[pos + 6] + (char)buf[pos + 7];

                        if (type == "moov") return true;
                        if (type == "mdat") return false;          // mdat 在前、moov 在后 → 索引还没到
                        if (size < 8) break;
                        if (pos + size > n) break;                 // 盒子还没下完
                        pos += (int)size;
                    }
                    return false;
                }
            }
            catch { return false; }
        }
    }
}
