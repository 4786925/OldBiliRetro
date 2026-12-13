using System;

namespace OldBiliRetro
{
    /// <summary>
    /// 可自动扩容的 int 数组。用它代替定长数组，避免"加了新条目就数组越界"
    /// 导致进程静默退出（.NET CF 未捕获异常会直接结束程序）。
    /// 读越界返回 -1（当作"没有这个位置"），写越界自动扩容。
    /// </summary>
    public class IntBag
    {
        int[] a = new int[0];

        public int Length { get { return a.Length; } }

        public int this[int i]
        {
            get
            {
                if (i < 0 || i >= a.Length) return -1;
                return a[i];
            }
            set
            {
                if (i < 0) return;
                if (i >= a.Length) Array.Resize(ref a, i + 8);   // 留 8 个余量
                a[i] = value;
            }
        }

        /// <summary>全部清成 -1（相当于"这些行还没画"）。</summary>
        public void Reset()
        {
            for (int i = 0; i < a.Length; i++) a[i] = -1;
        }

        public void Clear() { a = new int[0]; }
    }
}
