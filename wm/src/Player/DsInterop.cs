using System;
using System.Runtime.InteropServices;

namespace OldBiliRetro.Player
{
    /// <summary>播放器日志回调。</summary>
    public delegate void PlayerLog(string s);

    /// <summary>
    /// DirectShow 最小接口集（quartz.dll 系统自带，不依赖 OEM 装了什么播放器）。
    /// 方法顺序必须与 DirectShow 头文件完全一致，否则虚表错位会直接崩。
    /// </summary>
    static class DsNative
    {
        public const int CLSCTX_INPROC_SERVER = 1;

        // 关键：第五个参数必须是 [MarshalAs(IUnknown)] out object。
        // 用 out IntPtr + Marshal.GetObjectForIUnknown 在 CF 上会抛 E_NOTIMPL。
        [DllImport("ole32.dll")]
        public static extern int CoCreateInstance(ref Guid clsid, IntPtr outer, int clsctx,
                                                 ref Guid iid,
                                                 [MarshalAs(UnmanagedType.IUnknown)] out object ppv);

        [DllImport("ole32.dll")]
        public static extern int CoInitializeEx(IntPtr pvReserved, int coInit);

        public const int COINIT_APARTMENTTHREADED = 2;

        public static readonly Guid CLSID_FilterGraph = new Guid("e436ebb3-524f-11ce-9f53-0020af0ba770");
        public static readonly Guid IID_IGraphBuilder = new Guid("56a868a9-0ad4-11ce-b03a-0020af0ba770");
        public static readonly Guid IID_IMediaControl = new Guid("56a868b1-0ad4-11ce-b03a-0020af0ba770");
        public static readonly Guid IID_IMediaEvent = new Guid("56a868b6-0ad4-11ce-b03a-0020af0ba770");
        public static readonly Guid IID_IMediaSeeking = new Guid("36b73880-c2c8-11cf-8b46-00805f6cef60");
        public static readonly Guid IID_IVideoWindow = new Guid("56a868b4-0ad4-11ce-b03a-0020af0ba770");
        public static readonly Guid IID_IBasicAudio = new Guid("56a868b3-0ad4-11ce-b03a-0020af0ba770");

        // 播放状态
        public const int StateStopped = 0, StatePaused = 1, StateRunning = 2;

        // 事件
        public const int EC_COMPLETE = 0x01;

        // 窗口样式
        public const int WS_CHILD = 0x40000000;
        public const int WS_CLIPCHILDREN = 0x02000000;
        public const int WS_CLIPSIBLINGS = 0x04000000;

        public delegate void Action();
        public static string LastError;

        /// <summary>创建 COM 对象。CF 只支持这种"直接 marshal 成 object"的写法。</summary>
        public static object Create(Guid clsid, Guid iid)
        {
            try
            {
                object o;
                int hr = CoCreateInstance(ref clsid, IntPtr.Zero, CLSCTX_INPROC_SERVER, ref iid, out o);
                if (hr < 0 || o == null)
                {
                    LastError = "CoCreateInstance hr=0x" + hr.ToString("x8");
                    return null;
                }
                LastError = null;
                return o;
            }
            catch (Exception e)
            {
                LastError = e.GetType().Name + " " + e.Message;
                return null;
            }
        }

        /// <summary>
        /// 显式 QueryInterface。CF 上 CType/(IFoo)obj 不会做 QI，必须自己走
        /// GetIUnknownForObject + QueryInterface + GetObjectForIUnknown。
        /// </summary>
        public static object QueryByIid(object from, Guid iid)
        {
            if (from == null) return null;
            IntPtr pUnk = IntPtr.Zero, pInt = IntPtr.Zero;
            try
            {
                pUnk = Marshal.GetIUnknownForObject(from);
                if (Marshal.QueryInterface(pUnk, ref iid, out pInt) == 0)
                    return Marshal.GetObjectForIUnknown(pInt);
                return null;
            }
            catch { return null; }
            finally
            {
                // 不释放 pInt：CF 的 GetObjectForIUnknown 未必 AddRef，
                // 提前 Release 会让 RCW 变成野指针（表现为各种诡异的 InvalidCast/AV）。
                if (pUnk != IntPtr.Zero) Marshal.Release(pUnk);
            }
        }
    }

    /// <summary>FilterGraph 的 coclass 声明。CF 上 new 它会触发 CoCreateInstance。</summary>
    [ComImport, Guid("e436ebb3-524f-11ce-9f53-0020af0ba770")]
    class FilterGraphCoClass
    {
    }

    [ComImport, Guid("56a868a9-0ad4-11ce-b03a-0020af0ba770"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IGraphBuilder
    {
        // IFilterGraph
        int AddFilter(IntPtr pFilter, [MarshalAs(UnmanagedType.LPWStr)] string name);
        int RemoveFilter(IntPtr pFilter);
        int EnumFilters(out IntPtr ppEnum);
        int FindFilterByName([MarshalAs(UnmanagedType.LPWStr)] string name, out IntPtr ppFilter);
        int ConnectDirect(IntPtr pinOut, IntPtr pinIn, IntPtr pmt);
        int Reconnect(IntPtr pin);
        int Disconnect(IntPtr pin);
        int SetDefaultSyncSource();
        // IGraphBuilder
        int Connect(IntPtr pinOut, IntPtr pinIn);
        int Render(IntPtr pinOut);
        int RenderFile([MarshalAs(UnmanagedType.BStr)] string file, [MarshalAs(UnmanagedType.BStr)] string playList);
        int AddSourceFilter([MarshalAs(UnmanagedType.BStr)] string fileName, [MarshalAs(UnmanagedType.BStr)] string filterName, out IntPtr ppFilter);
        int SetLogFile(IntPtr hFile);
        int Abort();
        int ShouldOperationContinue();
    }

    [ComImport, Guid("56a868b1-0ad4-11ce-b03a-0020af0ba770"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMediaControl
    {
        int Run();
        int Pause();
        int Stop();
        int GetState(int msTimeout, out int state);
        int RenderFile([MarshalAs(UnmanagedType.BStr)] string file);
        int AddSourceFilter([MarshalAs(UnmanagedType.BStr)] string fileName, out object filter);
        int get_FilterCollection(out object fs);
        int get_RegFilterCollection(out object fs);
        int StopWhenReady();
    }

    [ComImport, Guid("56a868b6-0ad4-11ce-b03a-0020af0ba770"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMediaEvent
    {
        int GetEvent(out int evCode, out IntPtr p1, out IntPtr p2, int msTimeout);
        int CancelDefaultHandling(int evCode);
        int RestoreDefaultHandling(int evCode);
        int FreeEventParams(int evCode, IntPtr p1, IntPtr p2);
    }

    [ComImport, Guid("36b73880-c2c8-11cf-8b46-00805f6cef60"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMediaSeeking
    {
        int GetCapabilities(out int caps);
        int CheckCapabilities(ref int caps);
        int IsFormatSupported(ref Guid fmt);
        int QueryPreferredFormat(out Guid fmt);
        int GetTimeFormat(out Guid fmt);
        int IsUsingTimeFormat(ref Guid fmt);
        int SetTimeFormat(ref Guid fmt);
        int GetDuration(out long dur);
        int GetStopPosition(out long pos);
        int SetPositions(ref long current, int curFlags, ref long stop, int stopFlags);
        int GetCurrentPosition(out long pos);
        int GetRate(out double rate);
        int SetRate(double rate);
        int GetPreroll(out long preroll);
    }

    [ComImport, Guid("56a868b4-0ad4-11ce-b03a-0020af0ba770"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IVideoWindow
    {
        int put_Caption([MarshalAs(UnmanagedType.BStr)] string caption);
        int get_Caption(out IntPtr caption);
        int put_WindowStyle(int style);
        int get_WindowStyle(out int style);
        int put_WindowStyleEx(int style);
        int get_WindowStyleEx(out int style);
        int put_AutoShow(int show);
        int get_AutoShow(out int show);
        int put_WindowState(int state);
        int get_WindowState(out int state);
        int put_BackgroundPalette(int enable);
        int get_BackgroundPalette(out int enable);
        int put_Visible(int visible);
        int get_Visible(out int visible);
        int put_Left(int left);
        int get_Left(out int left);
        int put_Width(int width);
        int get_Width(out int width);
        int put_Top(int top);
        int get_Top(out int top);
        int put_Height(int height);
        int get_Height(out int height);
        int put_Owner(IntPtr owner);
        int get_Owner(out IntPtr owner);
        int put_MessageDrain(IntPtr drain);
        int get_MessageDrain(out IntPtr drain);
        int get_BorderColor(out int color);
        int put_BorderColor(int color);
        int get_FullScreenMode(out int fs);
        int put_FullScreenMode(int fs);
        int SetWindowForeground(int focus);
        int NotifyOwnerMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);
        int SetWindowPosition(int left, int top, int width, int height);
        int GetWindowPosition(out int left, out int top, out int width, out int height);
        int GetMinIdealImageSize(out int width, out int height);
        int GetMaxIdealImageSize(out int width, out int height);
        int GetRestorePosition(out int left, out int top, out int width, out int height);
        int HideCursor(int hide);
        int IsCursorHidden(out int hidden);
    }

    [ComImport, Guid("56a868b3-0ad4-11ce-b03a-0020af0ba770"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IBasicAudio
    {
        int put_Volume(int volume);
        int get_Volume(out int volume);
        int put_Balance(int balance);
        int get_Balance(out int balance);
    }
}
