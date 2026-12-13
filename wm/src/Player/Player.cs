using System;
using System.Runtime.InteropServices;

namespace OldBiliRetro.Player
{
    /// <summary>
    /// DirectShow 播放器封装。视频直接渲染到我们传入的窗口句柄里，
    /// 不依赖设备上装了什么播放器（quartz.dll 是系统组件）。
    /// </summary>
    public class DsPlayer
    {
        IGraphBuilder graph;
        IMediaControl control;
        IMediaEvent events;
        IMediaSeeking seeking;
        IVideoWindow video;
        IBasicAudio audio;

        public string LastError;
        public static PlayerLog Log;
        public static bool EmbedVideo = false;   // false = 让 DShow 自己开窗口（先验证能不能出画面）
        public bool IsOpen { get { return control != null; } }

        static bool comReady;

        public static void EnsureCom()
        {
            if (comReady) return;
            try { DsNative.CoInitializeEx(IntPtr.Zero, DsNative.COINIT_APARTMENTTHREADED); }
            catch { }
            comReady = true;
        }

        /// <summary>打开一个 URL（通常是本地代理 http://127.0.0.1:8899/v.mp4）。</summary>
        public bool Open(string url, IntPtr ownerHwnd, int x, int y, int w, int h)
        {
            EnsureCom();
            Close();

            try
            {
                object o = DsNative.Create(DsNative.CLSID_FilterGraph, DsNative.IID_IGraphBuilder);
                if (o == null) { LastError = "创建 FilterGraph 失败: " + (DsNative.LastError ?? "?"); return false; }

                // 对象本身就是 IGraphBuilder，纯转换即可
                graph = o as IGraphBuilder;
                if (graph == null) { LastError = "对象不是 IGraphBuilder"; return false; }

                // 其余接口必须显式 QI（CF 不做自动 QueryInterface）
                control = (IMediaControl)DsNative.QueryByIid(o, DsNative.IID_IMediaControl);
                events = (IMediaEvent)DsNative.QueryByIid(o, DsNative.IID_IMediaEvent);
                seeking = (IMediaSeeking)DsNative.QueryByIid(o, DsNative.IID_IMediaSeeking);
                video = (IVideoWindow)DsNative.QueryByIid(o, DsNative.IID_IVideoWindow);
                audio = (IBasicAudio)DsNative.QueryByIid(o, DsNative.IID_IBasicAudio);

                if (Log != null)
                    Log("接口: graph=ok control=" + (control != null) + " event=" + (events != null)
                        + " seek=" + (seeking != null) + " video=" + (video != null) + " audio=" + (audio != null));

                if (control == null) { LastError = "拿不到 IMediaControl"; return false; }

                int hr = graph.RenderFile(url, null);
                if (Log != null) Log("RenderFile hr=0x" + hr.ToString("x8"));
                if (hr < 0)
                {
                    LastError = "RenderFile hr=0x" + hr.ToString("x8");
                    Close();
                    return false;
                }

                // 图形管理器不一定实现 IVideoWindow，失败时从渲染器 filter 上找
                if (video == null && Log != null) Log("管理器没有 IVideoWindow，尝试过滤器");

                if (ownerHwnd != IntPtr.Zero && !EmbedVideo)
                {
                    if (Log != null) Log("不嵌入窗口，交给 DShow 自建");
                    ownerHwnd = IntPtr.Zero;
                }
                if (video != null && ownerHwnd != IntPtr.Zero)
                {
                    // 逐个调用、各自兜底：某一个方法接口不匹配时不至于整段失败
                    TryCall("put_Owner", delegate { video.put_Owner(ownerHwnd); });
                    TryCall("put_WindowStyle", delegate { video.put_WindowStyle(DsNative.WS_CHILD | DsNative.WS_CLIPCHILDREN | DsNative.WS_CLIPSIBLINGS); });
                    TryCall("SetWindowPosition", delegate { video.SetWindowPosition(x, y, w, h); });
                    TryCall("put_Visible", delegate { video.put_Visible(1); });
                }

                LastError = null;
                return true;
            }
            catch (Exception e)
            {
                LastError = e.GetType().Name + " " + e.Message;
                Close();
                return false;
            }
        }

        public bool Play()
        {
            if (control == null) { if (Log != null) Log("Play: control 为空"); return false; }
            if (Log != null) Log("Play: 调用 Run 前");
            int hr = control.Run();
            if (Log != null) Log("Play: Run 返回 0x" + hr.ToString("x8"));
            return hr >= 0;
        }

        public bool Pause()
        {
            if (control == null) return false;
            try { return control.Pause() >= 0; } catch { return false; }
        }

        public bool Stop()
        {
            if (control == null) return false;
            try { return control.Stop() >= 0; } catch { return false; }
        }

        public int State
        {
            get
            {
                if (control == null) return DsNative.StateStopped;
                int st;
                try { return control.GetState(0, out st) >= 0 ? st : DsNative.StateStopped; }
                catch { return DsNative.StateStopped; }
            }
        }

        /// <summary>当前位置（毫秒）。</summary>
        public long PositionMs
        {
            get
            {
                if (seeking == null) return 0;
                long p;
                try { return seeking.GetCurrentPosition(out p) >= 0 ? p / 10000 : 0; }
                catch { return 0; }
            }
            set
            {
                if (seeking == null) return;
                try
                {
                    long t = value * 10000;
                    long stop = 0;
                    seeking.SetPositions(ref t, 1 /*Absolute*/, ref stop, 0 /*NoChange*/);
                }
                catch { }
            }
        }

        public long DurationMs
        {
            get
            {
                if (seeking == null) return 0;
                long d;
                try { return seeking.GetDuration(out d) >= 0 ? d / 10000 : 0; }
                catch { return 0; }
            }
        }

        public void SetRect(int x, int y, int w, int h)
        {
            if (video == null) return;
            try { video.SetWindowPosition(x, y, w, h); } catch { }
        }

        public static bool EnableAudio = false;

        public void SetVolume(int v)
        {
            if (!EnableAudio || audio == null) return;
            try { audio.put_Volume(v); } catch { }
        }

        /// <summary>倍速：1.0 正常，2.0 双速（不是所有解码器都支持）。</summary>
        public bool SetRate(double rate)
        {
            if (seeking == null) return false;
            try { return seeking.SetRate(rate) >= 0; } catch { return false; }
        }

        /// <summary>取一个播放事件（不发消息，靠轮询）。返回 true 表示播完了。</summary>
        public bool PollComplete()
        {
            if (events == null) return false;
            try
            {
                int code;
                IntPtr p1, p2;
                while (events.GetEvent(out code, out p1, out p2, 0) >= 0)
                {
                    bool done = (code == DsNative.EC_COMPLETE);
                    events.FreeEventParams(code, p1, p2);
                    if (done) return true;
                }
            }
            catch { }
            return false;
        }

        void TryCall(string name, DsNative.Action a)
        {
            try { a(); if (Log != null) Log("  " + name + " ok"); }
            catch (Exception e) { if (Log != null) Log("  " + name + " 失败: " + e.GetType().Name + " " + e.Message); }
        }

        public void Close()
        {
            try { if (control != null) control.Stop(); } catch { }
            try { if (video != null) { video.put_Visible(0); video.put_Owner(IntPtr.Zero); } } catch { }
            try { if (graph != null) Marshal.ReleaseComObject(graph); } catch { }
            graph = null; control = null; events = null; seeking = null; video = null; audio = null;
        }
    }
}
