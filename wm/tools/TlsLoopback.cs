using System;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using OldBiliRetro.Crypto;

namespace OldBiliRetro.Tools
{
    /// <summary>
    /// 离线握手测试。三趟：
    ///   1) 原始 TlsClient（CBC）
    ///   2) TlsHttp 连发两次请求（验证 keep-alive 连接复用）
    ///   3) 强制 GCM（0xC02F）握手 + 收发
    /// </summary>
    static class TlsLoopback
    {
        const int PORT = 4433;

        public static int Run(string thumbprint)
        {
            Console.WriteLine("=== TLS 1.2 本机回环 ===");
            X509Certificate2 cert = FindCert(thumbprint);
            if (cert == null) { Console.WriteLine("FAIL 找不到测试证书"); return 1; }

            Exception serverErr = null;
            string serverSaw = null;

            Thread th = new Thread(delegate ()
            {
                try
                {
                    TcpListener listener = new TcpListener(IPAddress.Loopback, PORT);
                    listener.Start();

                    // 第 1 趟：原始客户端
                    ServeOne(listener, cert, delegate (SslStream ssl)
                    {
                        byte[] greet = Encoding.ASCII.GetBytes("GREETING");
                        ssl.Write(greet); ssl.Flush();
                        byte[] req = new byte[1024];
                        ssl.Read(req, 0, req.Length);
                        ssl.Write(Encoding.ASCII.GetBytes(
                            "HTTP/1.1 200 OK\r\nContent-Length: 12\r\n\r\nhello oldbil"));
                        ssl.Flush();
                        serverSaw = ssl.SslProtocol + " / " + ssl.CipherAlgorithm;
                    });

                    // 第 2 趟：keep-alive，同一条连接两次请求
                    ServeOne(listener, cert, delegate (SslStream ssl)
                    {
                        byte[] req = new byte[1024];
                        ssl.Read(req, 0, req.Length);
                        StringBuilder sb = new StringBuilder();
                        sb.Append("HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\n");
                        int total = 40000, pos = 0;
                        while (pos < total)
                        {
                            int cl = Math.Min(1000, total - pos);
                            sb.Append(cl.ToString("x")).Append("\r\n");
                            sb.Append(new string('x', cl)).Append("\r\n");
                            pos += cl;
                        }
                        sb.Append("0\r\n\r\n");
                        ssl.Write(Encoding.ASCII.GetBytes(sb.ToString()));
                        ssl.Flush();

                        byte[] req2 = new byte[1024];
                        ssl.Read(req2, 0, req2.Length);
                        ssl.Write(Encoding.ASCII.GetBytes(
                            "HTTP/1.1 200 OK\r\nContent-Length: 6\r\n\r\nsecond"));
                        ssl.Flush();
                    });

                    // 第 3 趟：GCM
                    ServeOne(listener, cert, delegate (SslStream ssl)
                    {
                        byte[] req = new byte[1024];
                        ssl.Read(req, 0, req.Length);
                        ssl.Write(Encoding.ASCII.GetBytes(
                            "HTTP/1.1 200 OK\r\nContent-Length: 6\r\n\r\ngcmok!"));
                        ssl.Flush();
                    });

                    listener.Stop();
                }
                catch (Exception e) { serverErr = e; }
            });
            th.IsBackground = true;
            th.Start();
            Thread.Sleep(300);

            int fails = 0;

            // ---- 1) 原始客户端
            TlsClient c1 = new TlsClient();
            c1.SkipChainCheck = true;
            c1.Log = delegate (string s) { Console.WriteLine("  " + s); };
            string e1;
            if (!c1.Connect("127.0.0.1", PORT, out e1))
            { Console.WriteLine("FAIL 原始握手: " + e1); fails++; }
            else
            {
                c1.SendApp(Encoding.ASCII.GetBytes("GET / HTTP/1.1\r\nHost: localhost\r\n\r\n"));
                string rerr;
                byte[] r = c1.ReadAll(out rerr);
                string body = r == null ? "" : Encoding.ASCII.GetString(r, 0, r.Length);
                if (body.IndexOf("hello oldbil") >= 0) Console.WriteLine("PASS 原始客户端收发");
                else { Console.WriteLine("FAIL 原始客户端: " + (rerr ?? body)); fails++; }
                c1.Close();
            }

            // ---- 2) keep-alive 两次请求
            TlsHttp.SkipChainCheck = true;
            int st2; string e2;
            string b2 = TlsHttp.Get("127.0.0.1", PORT, "/first", out st2, out e2);
            if (b2 == null || b2.Length != 40000)
            { Console.WriteLine("FAIL keep-alive 第一次: " + (b2 == null ? e2 : ("len=" + b2.Length))); fails++; }
            else Console.WriteLine("PASS keep-alive 第一次 40000 字节");

            int st3; string e3;
            string b3 = TlsHttp.Get("127.0.0.1", PORT, "/second", out st3, out e3);
            if (b3 != "second")
            { Console.WriteLine("FAIL keep-alive 第二次: " + (b3 ?? e3)); fails++; }
            else Console.WriteLine("PASS keep-alive 第二次（复用同一条连接）");
            TlsHttp.Drop();

            // ---- 3) GCM
            TlsClient g = new TlsClient();
            g.SkipChainCheck = true;
            g.ForceGcm = true;
            string e4;
            if (!g.Connect("127.0.0.1", PORT, out e4))
            { Console.WriteLine("FAIL GCM 握手: " + e4); fails++; }
            else
            {
                g.SendApp(Encoding.ASCII.GetBytes("GET /gcm HTTP/1.1\r\nHost: localhost\r\n\r\n"));
                string rerr2;
                byte[] gr = g.ReadAll(out rerr2);
                string gs = gr == null ? "" : Encoding.ASCII.GetString(gr, 0, gr.Length);
                if (gs.IndexOf("gcmok!") >= 0) Console.WriteLine("PASS GCM 握手 + 收发");
                else { Console.WriteLine("FAIL GCM: " + (rerr2 ?? gs)); fails++; }
                g.Close();
            }

            th.Join(2000);
            if (serverErr != null) Console.WriteLine("  服务器异常: " + serverErr.GetType().Name + " " + serverErr.Message);
            if (serverSaw != null) Console.WriteLine("  服务器侧: " + serverSaw);
            Console.WriteLine(fails == 0 ? "=== 回环全过 ===" : "=== 失败 " + fails + " 项 ===");
            return fails;
        }

        static void ServeOne(TcpListener listener, X509Certificate2 cert, Action<SslStream> handler)
        {
            using (TcpClient c = listener.AcceptTcpClient())
            using (SslStream ssl = new SslStream(c.GetStream(), false))
            {
                ssl.AuthenticateAsServer(cert, false, SslProtocols.Tls12, false);
                handler(ssl);
            }
        }

        static X509Certificate2 FindCert(string thumbprint)
        {
            X509Store st = new X509Store(StoreName.My, StoreLocation.CurrentUser);
            st.Open(OpenFlags.ReadOnly);
            foreach (X509Certificate2 c in st.Certificates)
                if (string.Equals(c.Thumbprint, thumbprint, StringComparison.OrdinalIgnoreCase))
                    return c;
            return null;
        }
    }
}
