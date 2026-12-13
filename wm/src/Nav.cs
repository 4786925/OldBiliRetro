using System;
using System.Collections;

namespace OldBiliRetro
{
    /// <summary>
    /// 一个页面在导航栈里的完整状态。
    /// 页面之间不再共享全局变量，返回时按自己的快照恢复。
    /// </summary>
    class NavState
    {
        /// <summary>页面类型（与 App.Page 同义）。</summary>
        public int Kind;

        // 通用
        public string Title = "";     // 页面标题
        public string Arg = "";       // 关键词 / mid 等

        // 列表类页面（评论/相关/作者/历史/下载）
        public string[] Rows;
        public string[] Subs;
        public string[] Ids;
        public bool Deletable;

        // 结果列表（搜索/首页）
        public string[][] Items;
        public int Sel;
        public int Scroll;

        // 评论页
        public ArrayList CommentList;
        public string CmtRootValue;
        public object RootCmt;
        public int CmtSortValue;

        // 搜索页
        public int SearchType;

        // 详情页
        public string Title2;         // 视频标题
        public string Meta;
        public string PubDateValue;
        public string Desc;
        public string Bvid;
        public string UpName;
        public string[][] Parts;
        public long Aid;
        public long UpMid;
    }

    /// <summary>
    /// 页面栈：Push 进新页、Back 出栈回到上一页。
    /// 这样"返回"永远是"回上一个页面"，不会跳错。
    /// </summary>
    static class Nav
    {
        static readonly ArrayList stack = new ArrayList();

        public static int Depth { get { return stack.Count; } }

        public static NavState Top
        {
            get { return stack.Count == 0 ? null : (NavState)stack[stack.Count - 1]; }
        }

        /// <summary>重置为根页面（首页）。</summary>
        public static NavState Reset(int kind)
        {
            stack.Clear();
            NavState s = new NavState();
            s.Kind = kind;
            stack.Add(s);
            return s;
        }

        public static NavState Push(int kind)
        {
            NavState s = new NavState();
            s.Kind = kind;
            stack.Add(s);
            return s;
        }

        /// <summary>出栈并返回新的栈顶（已经在根部时保持不动）。</summary>
        public static NavState Pop()
        {
            if (stack.Count > 1) stack.RemoveAt(stack.Count - 1);
            return Top;
        }

        public static bool CanGoBack { get { return stack.Count > 1; } }

        /// <summary>栈顶下面那页的类型（没有则 -1）。</summary>
        public static int PreviousKind
        {
            get { return stack.Count > 1 ? ((NavState)stack[stack.Count - 2]).Kind : -1; }
        }
    }
}
