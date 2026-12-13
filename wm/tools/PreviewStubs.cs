// 仅供桌面预览工具使用的最小桩（不参与设备构建）
using System;

namespace OldBiliRetro
{
    public static class Session
    {
        public static string Get(string key) { return null; }
        public static bool Set(string key, string value) { return true; }
        public static bool Remove(string key) { return true; }
        public static bool Init() { return true; }
        public static string SelfTest() { return "preview"; }
    }
}
