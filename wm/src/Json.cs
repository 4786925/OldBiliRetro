using System;
using System.Collections;
using System.Text;

namespace OldBiliRetro
{
    /// <summary>
    /// 极简 JSON 解析器。CF 上没有 Newtonsoft（太大）也没有 System.Text.Json，
    /// 用 Hashtable / ArrayList 装结果，够取字段就行。
    /// </summary>
    public static class Json
    {
        public static object Parse(string s)
        {
            if (s == null) return null;
            int i = 0;
            return Value(s, ref i);
        }

        static void Ws(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }

        static object Value(string s, ref int i)
        {
            Ws(s, ref i);
            if (i >= s.Length) return null;
            char c = s[i];
            if (c == '{') return Obj(s, ref i);
            if (c == '[') return Arr_(s, ref i);
            if (c == '"') return Str_(s, ref i);
            if (c == 't') { i += 4; return true; }
            if (c == 'f') { i += 5; return false; }
            if (c == 'n') { i += 4; return null; }
            return Num(s, ref i);
        }

        static Hashtable Obj(string s, ref int i)
        {
            Hashtable h = new Hashtable();
            i++; // {
            while (true)
            {
                Ws(s, ref i);
                if (i >= s.Length) break;
                if (s[i] == '}') { i++; break; }
                if (s[i] == ',') { i++; continue; }
                string k = Str_(s, ref i);
                Ws(s, ref i);
                if (i < s.Length && s[i] == ':') i++;
                h[k] = Value(s, ref i);
            }
            return h;
        }

        static ArrayList Arr_(string s, ref int i)
        {
            ArrayList a = new ArrayList();
            i++; // [
            while (true)
            {
                Ws(s, ref i);
                if (i >= s.Length) break;
                if (s[i] == ']') { i++; break; }
                if (s[i] == ',') { i++; continue; }
                a.Add(Value(s, ref i));
            }
            return a;
        }

        static string Str_(string s, ref int i)
        {
            Ws(s, ref i);
            if (i >= s.Length || s[i] != '"') return null;
            i++;
            StringBuilder sb = new StringBuilder();
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') break;
                if (c == '\\' && i < s.Length)
                {
                    char e = s[i++];
                    switch (e)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case '/': sb.Append('/'); break;
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case 'u':
                            if (i + 4 <= s.Length)
                            {
                                int code = 0;
                                for (int k = 0; k < 4; k++)
                                {
                                    char hx = s[i + k];
                                    int v = hx >= '0' && hx <= '9' ? hx - '0'
                                          : hx >= 'a' && hx <= 'f' ? hx - 'a' + 10
                                          : hx >= 'A' && hx <= 'F' ? hx - 'A' + 10 : 0;
                                    code = code * 16 + v;
                                }
                                i += 4;
                                sb.Append((char)code);
                            }
                            break;
                        default: sb.Append(e); break;
                    }
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }

        static object Num(string s, ref int i)
        {
            int start = i;
            while (i < s.Length)
            {
                char c = s[i];
                if ((c >= '0' && c <= '9') || c == '-' || c == '+' || c == '.' || c == 'e' || c == 'E') i++;
                else break;
            }
            string t = s.Substring(start, i - start);
            double d;
            try { d = double.Parse(t); } catch { return 0; }
            return d;
        }

        // ---------------- 取值助手
        public static object Get(object o, string path)
        {
            if (o == null) return null;
            string[] parts = path.Split('.');
            object cur = o;
            foreach (string p in parts)
            {
                if (cur == null) return null;
                Hashtable h = cur as Hashtable;
                if (h == null) return null;
                cur = h[p];
            }
            return cur;
        }

        public static string S(object o, string path)
        {
            object v = Get(o, path);
            return v == null ? null : v.ToString();
        }

        public static long L(object o, string path)
        {
            object v = Get(o, path);
            if (v == null) return 0;
            if (v is double) return (long)(double)v;
            if (v is string) return ParseLong((string)v);
            return 0;
        }

        static long ParseLong(string s)
        {
            long v = 0; bool neg = false; int i = 0;
            if (s.Length > 0 && s[0] == '-') { neg = true; i = 1; }
            for (; i < s.Length; i++)
            {
                char c = s[i];
                if (c < '0' || c > '9') break;
                v = v * 10 + (c - '0');
            }
            return neg ? -v : v;
        }

        public static int I(object o, string path)
        {
            long v = L(o, path);
            if (v > int.MaxValue) return int.MaxValue;
            if (v < int.MinValue) return int.MinValue;
            return (int)v;
        }

        public static ArrayList A(object o, string path)
        {
            return Get(o, path) as ArrayList;
        }
    }
}
