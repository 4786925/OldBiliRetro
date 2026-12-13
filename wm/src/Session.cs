using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace OldBiliRetro
{
    /// <summary>
    /// 登录态存储：**只放设备，不放 SD 卡**。
    ///
    /// 设计取舍（2026-12-08 用户决定）：
    ///   - 换卡 = 掉登录，换来的是"卡丢了/被读卡器读了也不会泄露 SESSDATA"
    ///   - 因为文件永不离机，可以放心用 DPAPI（CryptProtectData）做设备绑定加密；
    ///     换到另一台设备上，DPAPI 解不开，这正是我们要的行为
    ///
    /// 目录：\Application Data\OldBiliRetro\session.bin（失败则退到 \My Documents\OldBiliRetro\）
    /// 格式：文件头 "OBW1" + 1 字节标志（1=DPAPI 加密, 0=明文兜底）+ 数据
    /// </summary>
    public static class Session
    {
        public static string Dir;
        public static string Mode = "none";
        public static string LastError;

        const int CRYPTPROTECT_UI_FORBIDDEN = 0x1;

        [StructLayout(LayoutKind.Sequential)]
        struct DATA_BLOB
        {
            public int cbData;
            public IntPtr pbData;
        }

        [DllImport("coredll.dll", SetLastError = true)]
        static extern bool CryptProtectData(ref DATA_BLOB pDataIn, string szDataDescr,
            IntPtr pOptionalEntropy, IntPtr pvReserved, IntPtr pPromptStruct, int dwFlags,
            ref DATA_BLOB pDataOut);

        [DllImport("coredll.dll", SetLastError = true)]
        static extern bool CryptUnprotectData(ref DATA_BLOB pDataIn, IntPtr ppszDataDescr,
            IntPtr pOptionalEntropy, IntPtr pvReserved, IntPtr pPromptStruct, int dwFlags,
            ref DATA_BLOB pDataOut);

        [DllImport("coredll.dll")]
        static extern IntPtr LocalFree(IntPtr h);

        static readonly string[] Candidates = {
            @"\Application Data\OldBiliRetro",
            @"\My Documents\OldBiliRetro",
            @"\OldBiliRetro"
        };

        public static bool Init()
        {
            // 旧版本目录名的会话文件迁移一次（改名 OldBiliWM -> OldBiliRetro）
            try
            {
                string oldDir = @"\Application Data\OldBiliWM";
                string newDir = @"\Application Data\OldBiliRetro";
                if (!File.Exists(newDir + "\\session.bin") && File.Exists(oldDir + "\\session.bin"))
                {
                    if (!Directory.Exists(newDir)) Directory.CreateDirectory(newDir);
                    File.Copy(oldDir + "\\session.bin", newDir + "\\session.bin", true);
                    LastError = "已从旧目录迁移会话";
                }
            }
            catch { }

            foreach (string d in Candidates)
            {
                try
                {
                    if (!Directory.Exists(d)) Directory.CreateDirectory(d);
                    Dir = d;
                    return true;
                }
                catch (Exception e) { LastError = d + " " + e.GetType().Name; }
            }
            return false;
        }

        public static string Path_
        {
            get { return Dir == null ? null : Dir + @"\session.bin"; }
        }

        public static bool Save(string text)
        {
            if (!Init()) { Mode = "nodir"; return false; }
            try
            {
                byte[] raw = Encoding.UTF8.GetBytes(text);
                byte[] payload = Protect(raw);
                byte flag = (payload == raw) ? (byte)0 : (byte)1;
                Mode = flag == 1 ? "dpapi" : "plain";

                using (FileStream fs = new FileStream(Path_, FileMode.Create, FileAccess.Write))
                {
                    fs.Write(new byte[] { (byte)'O', (byte)'B', (byte)'W', (byte)'1' }, 0, 4);
                    fs.WriteByte(flag);
                    fs.Write(payload, 0, payload.Length);
                }
                return true;
            }
            catch (Exception e) { LastError = "save " + e.GetType().Name; return false; }
        }

        public static string Load()
        {
            if (!Init()) return null;
            try
            {
                if (!File.Exists(Path_)) return null;
                byte[] all = ReadAll(Path_);
                if (all == null || all.Length < 5) return null;
                if (all[0] != 'O' || all[1] != 'B' || all[2] != 'W' || all[3] != '1') return null;
                byte flag = all[4];
                byte[] payload = new byte[all.Length - 5];
                Array.Copy(all, 5, payload, 0, payload.Length);
                if (flag == 1)
                {
                    byte[] plain = Unprotect(payload);
                    Mode = plain == null ? "dpapi-fail" : "dpapi";
                    return plain == null ? null : Encoding.UTF8.GetString(plain, 0, plain.Length);
                }
                Mode = "plain";
                return Encoding.UTF8.GetString(payload, 0, payload.Length);
            }
            catch (Exception e) { LastError = "load " + e.GetType().Name; return null; }
        }


        public static string SelfTest()
        {
            string probe = DateTime.Now.Ticks.ToString();
            if (!Set("selftest", probe)) return "session FAIL " + LastError;
            bool ok = (Get("selftest") == probe);
            return "session " + (ok ? "OK" : "FAIL(readback)") + " mode=" + Mode + " dir=" + Dir;
        }

        // ---------------- 简单的 key=value（buvid3 / buvid4 / 以后 SESSDATA 都放这）
        public static string Get(string key)
        {
            string text = Load();
            if (text == null) return null;
            string[] lines = text.Split('\n');
            string prefix = key + "=";
            for (int i = 0; i < lines.Length; i++)
                if (lines[i].StartsWith(prefix)) return lines[i].Substring(prefix.Length);
            return null;
        }

        public static bool Set(string key, string value)
        {
            System.Collections.Hashtable h = All();
            h[key] = value;
            StringBuilder sb = new StringBuilder();
            foreach (System.Collections.DictionaryEntry e in h)
                sb.Append(e.Key).Append('=').Append(e.Value).Append('\n');
            return Save(sb.ToString());
        }

        /// <summary>删除一个键（退出登录用）。</summary>
        public static bool Remove(string key)
        {
            System.Collections.Hashtable h = All();
            h.Remove(key);
            StringBuilder sb = new StringBuilder();
            foreach (System.Collections.DictionaryEntry e in h)
                sb.Append(e.Key).Append('=').Append(e.Value).Append('\n');
            return Save(sb.ToString());
        }

        static System.Collections.Hashtable All()
        {
            System.Collections.Hashtable h = new System.Collections.Hashtable();
            string text = Load();
            if (text == null) return h;
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                int eq = lines[i].IndexOf('=');
                if (eq > 0) h[lines[i].Substring(0, eq)] = lines[i].Substring(eq + 1);
            }
            return h;
        }

        // ---------------- DPAPI 包装
        static byte[] Protect(byte[] data)
        {
            try
            {
                IntPtr p = Marshal.AllocHGlobal(data.Length);
                Marshal.Copy(data, 0, p, data.Length);
                DATA_BLOB inb = new DATA_BLOB();
                inb.cbData = data.Length;
                inb.pbData = p;
                DATA_BLOB outb = new DATA_BLOB();
                bool ok = CryptProtectData(ref inb, "OldBiliRetro", IntPtr.Zero, IntPtr.Zero,
                    IntPtr.Zero, CRYPTPROTECT_UI_FORBIDDEN, ref outb);
                Marshal.FreeHGlobal(p);
                if (!ok || outb.pbData == IntPtr.Zero) return data;

                byte[] res = new byte[outb.cbData];
                Marshal.Copy(outb.pbData, res, 0, outb.cbData);
                LocalFree(outb.pbData);
                return res;
            }
            catch { return data; }
        }

        static byte[] Unprotect(byte[] data)
        {
            try
            {
                IntPtr p = Marshal.AllocHGlobal(data.Length);
                Marshal.Copy(data, 0, p, data.Length);
                DATA_BLOB inb = new DATA_BLOB();
                inb.cbData = data.Length;
                inb.pbData = p;
                DATA_BLOB outb = new DATA_BLOB();
                bool ok = CryptUnprotectData(ref inb, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero,
                    IntPtr.Zero, CRYPTPROTECT_UI_FORBIDDEN, ref outb);
                Marshal.FreeHGlobal(p);
                if (!ok || outb.pbData == IntPtr.Zero) return null;

                byte[] res = new byte[outb.cbData];
                Marshal.Copy(outb.pbData, res, 0, outb.cbData);
                LocalFree(outb.pbData);
                return res;
            }
            catch { return null; }
        }

        static byte[] ReadAll(string path)
        {
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read))
                {
                    int len = (int)fs.Length;
                    byte[] b = new byte[len];
                    int off = 0;
                    while (off < len)
                    {
                        int n = fs.Read(b, off, len - off);
                        if (n <= 0) break;
                        off += n;
                    }
                    return b;
                }
            }
            catch { return null; }
        }
    }
}
