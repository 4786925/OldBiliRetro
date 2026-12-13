using System;
using System.Collections;
using System.Net;
using System.Net.Sockets;
using System.Text;
using OldBiliRetro.Crypto;

namespace OldBiliRetro.Crypto
{
    /// <summary>
    /// 手写的 TLS 1.2 客户端。
    /// 套件：ECDHE_RSA_WITH_AES_128_CBC_SHA (0xC013)。
    /// 记录层：MAC-then-encrypt + 显式 IV（TLS 1.1+ 规则），SHA-1 MAC。
    /// 只实现握手 + 收发应用数据，不做会话恢复/重协商。
    /// </summary>
    public class TlsClient
    {
        public delegate void Logger(string s);
        public Logger Log = delegate { };

        // 记录类型
        const int CT_CHANGE_CIPHER_SPEC = 20, CT_ALERT = 21, CT_HANDSHAKE = 22, CT_APPDATA = 23;
        const int HT_CLIENT_HELLO = 1, HT_SERVER_HELLO = 2, HT_CERTIFICATE = 11,
                  HT_SERVER_KEY_EXCHANGE = 12, HT_SERVER_HELLO_DONE = 14,
                  HT_CLIENT_KEY_EXCHANGE = 16, HT_FINISHED = 20;
        const int CS_ECDHE_RSA_AES128_CBC_SHA = 0xC013;
        const int CS_ECDHE_RSA_AES128_GCM = 0xC02F;
        const int VER = 0x0303;

        Socket sock;
        byte[] clientRandom, serverRandom, masterSecret;
        byte[] clientMacKey, serverMacKey, clientKey, serverKey, clientIv, serverIv;
        int suite;
        int seqOut, seqIn;
        ArrayList transcript = new ArrayList();   // 握手消息原文，用于 Finished
        byte[] buf = new byte[8192];
        int bufLen, bufPos;

        public string PeerCertSha1;
        public bool SkipChainCheck;

        /// <summary>最近一次响应里的 Set-Cookie（登录要用）。</summary>
        public static readonly System.Collections.ArrayList LastSetCookies = new System.Collections.ArrayList();

        /// <summary>本次运行已验证过的叶子证书指纹（跳过重复验链）。</summary>
        static readonly System.Collections.Hashtable ValidatedChains = new System.Collections.Hashtable();
        public int ReadTimeoutMs = 12000;   // 网络读取超时
        public bool ForceGcm;         // 只提供 0xC02F（测试用）
        public bool MediaMode;        // 媒体流：只验 SKE 签名，不验到内置根（CDN 可能用别的 CA）
        public string DumpDir;   // 非空则把链上每张证书写到这个目录，便于离线分析   // 只给本地回环测试用

        // ---------------- 主流程
        public bool Connect(string host, int port, out string err)
        {
            err = null;
            try
            {
                Log("dns " + host);
                IPAddress ip = Resolve(host);
                if (ip == null) { err = "dns fail"; return false; }
                Log("ip " + ip);

                sock = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                IAsyncResult ar = sock.BeginConnect(new IPEndPoint(ip, port), null, null);
                if (!ar.AsyncWaitHandle.WaitOne(10000, false)) { err = "connect timeout"; return false; }
                sock.EndConnect(ar);
                Log("tcp connected");

                if (!Handshake(host, out err)) return false;
                return true;
            }
            catch (Exception e)
            {
                err = e.GetType().Name + ": " + e.Message;
                Log("EX " + err);
                return false;
            }
        }

        public static string LastDnsError;

        /// <summary>唤醒后复位网络相关静态状态。</summary>
        public static void ResetNetworkState()
        {
            LastDnsError = null;
        }

        static IPAddress Resolve(string host)
        {
            try { return IPAddress.Parse(host); } catch { }   // 是 IP 就直接用（CF 没有 TryParse）

            // 休眠唤醒后第一次解析经常失败，重试几次（设备刚恢复网络时尤其明显）
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    IPAddress[] a = Dns.GetHostEntry(host).AddressList;
                    for (int i = 0; i < a.Length; i++)
                        if (a[i].AddressFamily == AddressFamily.InterNetwork) return a[i];
                    if (a.Length > 0) return a[0];
                }
                catch (Exception e)
                {
                    LastDnsError = e.GetType().Name;
                }
                if (attempt < 2) System.Threading.Thread.Sleep(400);
            }
            return null;
        }

        // ---------------- 握手
        bool Handshake(string host, out string err)
        {
            err = null;

            clientRandom = Random32();
            byte[] hello = BuildClientHello(host);
            SendHandshake(hello);
            Log("client hello sent (" + hello.Length + " bytes)");

            bool gotCert = false, gotSKE = false, gotDone = false;
            byte[] serverPub = null, skeSigned = null, skeSig = null;
            X509 leaf = null;
            System.Collections.Generic.List<byte[]> chainDers = new System.Collections.Generic.List<byte[]>();

            while (!gotDone)
            {
                int type; byte[] rec;
                if (!ReadRecord(out type, out rec, out err)) return false;
                if (type == CT_ALERT)
                {
                    int lv = rec.Length > 0 ? rec[0] : -1;
                    int ds = rec.Length > 1 ? rec[1] : -1;
                    err = "服务器拒绝握手 alert level=" + lv + " (" + AlertName(ds) + ")";
                    Log("alert level=" + lv + " desc=" + ds + " " + AlertName(ds));
                    return false;
                }
                if (type != CT_HANDSHAKE) { err = "unexpected record " + type; return false; }

                int p = 0;
                while (p + 4 <= rec.Length)
                {
                    int ht = rec[p];
                    int len = (rec[p + 1] << 16) | (rec[p + 2] << 8) | rec[p + 3];
                    if (p + 4 + len > rec.Length) { err = "handshake trunc"; return false; }
                    byte[] body = new byte[len];
                    Array.Copy(rec, p + 4, body, 0, len);
                    transcript.Add(HandshakeMsg(ht, body));

                    if (ht == HT_SERVER_HELLO)
                    {
                        if (!ParseServerHello(body, out err)) return false;
                    }
                    else if (ht == HT_CERTIFICATE)
                    {
                        byte[][] ders;
                        if (!ParseCertificate(body, out ders, out err)) return false;
                        chainDers.AddRange(ders);
                        if (DumpDir != null) DumpChain(ders);
                        leaf = X509.Parse(ders[0]);
                        PeerCertSha1 = Sha1Hex(ders[0]);
                        gotCert = true;
                        Log("cert chain " + ders.Length + " 张, leaf sha1=" + PeerCertSha1);
                    }
                    else if (ht == HT_SERVER_KEY_EXCHANGE)
                    {
                        if (!ParseSKE(body, out serverPub, out skeSigned, out skeSig, out err)) return false;
                        gotSKE = true;
                    }
                    else if (ht == HT_SERVER_HELLO_DONE)
                    {
                        gotDone = true;
                    }
                    p += 4 + len;
                }
            }

            if (!gotCert || !gotSKE) { err = "missing cert/ske"; return false; }

            // 验链：必须一路验到内置根，且域名匹配
            if (MediaMode)
            {
                Log("媒体流模式：跳过根校验，leaf sha1=" + PeerCertSha1);
            }
            else if (!SkipChainCheck)
            {
                string cerr = Chain.Validate(chainDers.ToArray(), Crypto.Roots.All(), host);
                if (cerr != null) { err = "证书校验失败: " + cerr; return false; }
                Log("证书链校验通过（" + chainDers.Count + " 张，验到内置根）");
            }
            else Log("!! SkipChainCheck，跳过验链（仅测试）");

            // 验 SKE 签名
            byte[] tbs = Hmac.Cat(Hmac.Cat(clientRandom, serverRandom), skeSigned);
            byte[] h = Sha256.Hash(tbs);
            if (!Rsa.VerifySha256(leaf.RsaModulus, leaf.RsaExponent, skeSig, h))
            { err = "SKE signature verify failed"; return false; }
            Log("SKE signature ok");

            // 自己的 ECDHE
            byte[] priv = Random32();
            EcP256.Point P = EcP256.Generator();
            EcP256.Point myPub = EcP256.Mul(priv, P);

            byte[] peerX = new byte[32], peerY = new byte[32];
            Array.Copy(serverPub, 1, peerX, 0, 32);
            Array.Copy(serverPub, 33, peerY, 0, 32);
            EcP256.Point peer = EcP256.FromXY(peerX, peerY);
            if (!EcP256.OnCurve(peer)) { err = "server point not on curve"; return false; }

            EcP256.Point shared = EcP256.Mul(priv, peer);
            byte[] preMaster = EcP256.ToX(shared);
            Log("ecdh done");

            masterSecret = TlsPrf.MasterSecret(preMaster, clientRandom, serverRandom);
            DeriveKeys();
            Log("keys derived");

            // ClientKeyExchange
            byte[] cke = new byte[1 + 65];
            cke[0] = 65;
            cke[1] = 0x04;
            Array.Copy(EcP256.ToX(myPub), 0, cke, 2, 32);
            Array.Copy(EcP256.ToY(myPub), 0, cke, 34, 32);
            SendHandshake(HandshakeMsg(HT_CLIENT_KEY_EXCHANGE, cke));
            Log("client key exchange sent");

            // CCS
            SendRecord(CT_CHANGE_CIPHER_SPEC, new byte[] { 1 });
            Log("ccs sent");

            // Finished（从这里开始记录加密）
            byte[] fin = VerifyData("client finished");
            byte[] finMsg = HandshakeMsg(HT_FINISHED, fin);
            transcript.Add(finMsg);
            SendEncrypted(CT_HANDSHAKE, finMsg);
            Log("client finished sent");

            // 服务器 CCS + Finished
            int t2; byte[] r2;
            if (!ReadRecord(out t2, out r2, out err)) return false;
            if (t2 != CT_CHANGE_CIPHER_SPEC) { err = "expect server ccs, got " + t2; return false; }
            Log("server ccs ok");

            if (!ReadRecord(out t2, out r2, out err)) return false;
            if (t2 != CT_HANDSHAKE || r2.Length < 4 || r2[0] != HT_FINISHED)
            { err = "expect server finished, got " + t2; return false; }

            byte[] expect = VerifyData("server finished");
            for (int i = 0; i < 12; i++)
                if (r2[4 + i] != expect[i]) { err = "server finished mismatch"; return false; }
            Log("server finished ok — handshake complete");
            return true;
        }

        byte[] VerifyData(string label)
        {
            byte[] all = ConcatTranscript();
            byte[] h = Sha256.Hash(all);
            return TlsPrf.Prf(masterSecret, label, h, 12);
        }

        byte[] ConcatTranscript()
        {
            int n = 0;
            foreach (byte[] b in transcript) n += b.Length;
            byte[] r = new byte[n];
            int p = 0;
            foreach (byte[] b in transcript) { Array.Copy(b, 0, r, p, b.Length); p += b.Length; }
            return r;
        }

        void DeriveKeys()
        {
            if (suite == CS_ECDHE_RSA_AES128_GCM)
            {
                // GCM：无 MAC key，enc 16，fixed iv 4
                byte[] kb = TlsPrf.Keys(masterSecret, serverRandom, clientRandom, 40);
                clientKey = Slice(kb, 0, 16);
                serverKey = Slice(kb, 16, 16);
                clientIv = Slice(kb, 32, 4);
                serverIv = Slice(kb, 36, 4);
                clientMacKey = serverMacKey = new byte[0];
            }
            else
            {
                // CBC：mac(20) + mac(20) + key(16) + key(16) + iv(16) + iv(16)
                byte[] kb = TlsPrf.Keys(masterSecret, serverRandom, clientRandom, 104);
                clientMacKey = Slice(kb, 0, 20);
                serverMacKey = Slice(kb, 20, 20);
                clientKey = Slice(kb, 40, 16);
                serverKey = Slice(kb, 56, 16);
            }
        }

        // ---------------- 消息构造
        byte[] BuildClientHello(string host)
        {
            System.Collections.Generic.List<byte> b = new System.Collections.Generic.List<byte>();
            b.Add(0x03); b.Add(0x03);                       // client_version
            b.AddRange(clientRandom);
            b.Add(0);                                        // session id len
            if (ForceGcm)
            {
                b.Add(0x00); b.Add(0x02);
                b.Add(0xC0); b.Add(0x2F);
            }
            else
            {
                b.Add(0x00); b.Add(0x04);
                b.Add(0xC0); b.Add(0x13);                    // ECDHE_RSA_AES128_CBC_SHA（快）
                b.Add(0xC0); b.Add(0x2F);                    // ECDHE_RSA_AES128_GCM_SHA256
            }
            b.Add(0x01); b.Add(0x00);                        // compression: null

            byte[] sni = ExtSni(host);
            byte[] groups = Ext(0x000A, new byte[] { 0x00, 0x02, 0x00, 0x17 });
            byte[] ecpf = Ext(0x000B, new byte[] { 0x01, 0x00 });
            byte[] sigalgs = Ext(0x000D, new byte[] { 0x00, 0x02, 0x04, 0x01 }); // rsa_pkcs1_sha256

            int extLen = sni.Length + groups.Length + ecpf.Length + sigalgs.Length;
            b.Add((byte)(extLen >> 8)); b.Add((byte)extLen);
            b.AddRange(sni); b.AddRange(groups); b.AddRange(ecpf); b.AddRange(sigalgs);

            return HandshakeMsg(HT_CLIENT_HELLO, b.ToArray());
        }

        static byte[] Ext(int type, byte[] data)
        {
            byte[] r = new byte[4 + data.Length];
            r[0] = (byte)(type >> 8); r[1] = (byte)type;
            r[2] = (byte)(data.Length >> 8); r[3] = (byte)data.Length;
            Array.Copy(data, 0, r, 4, data.Length);
            return r;
        }

        static byte[] ExtSni(string host)
        {
            byte[] n = Encoding.UTF8.GetBytes(host);
            byte[] d = new byte[5 + n.Length];
            d[0] = (byte)((n.Length + 3) >> 8); d[1] = (byte)(n.Length + 3);
            d[2] = 0;                            // host_name
            d[3] = (byte)(n.Length >> 8); d[4] = (byte)n.Length;
            Array.Copy(n, 0, d, 5, n.Length);
            return Ext(0x0000, d);
        }

        static byte[] HandshakeMsg(int type, byte[] body)
        {
            byte[] r = new byte[4 + body.Length];
            r[0] = (byte)type;
            r[1] = (byte)(body.Length >> 16);
            r[2] = (byte)(body.Length >> 8);
            r[3] = (byte)body.Length;
            Array.Copy(body, 0, r, 4, body.Length);
            return r;
        }

        // ---------------- 解析
        bool ParseServerHello(byte[] b, out string err)
        {
            err = null;
            int p = 0;
            int ver = (b[p] << 8) | b[p + 1]; p += 2;
            serverRandom = Slice(b, p, 32); p += 32;
            int sidLen = b[p++]; p += sidLen;
            int cs = (b[p] << 8) | b[p + 1]; p += 2;
            int comp = b[p]; p += 1;
            Log("server hello ver=" + ver.ToString("x4") + " cs=" + cs.ToString("x4") + " comp=" + comp
                + (cs == CS_ECDHE_RSA_AES128_GCM ? " (GCM)" : cs == CS_ECDHE_RSA_AES128_CBC_SHA ? " (CBC)" : ""));
            if (cs != CS_ECDHE_RSA_AES128_CBC_SHA && cs != CS_ECDHE_RSA_AES128_GCM)
            { err = "server picked cipher " + cs.ToString("x4") + "（不支持）"; return false; }
            suite = cs;
            return true;
        }

        bool ParseCertificate(byte[] b, out byte[][] ders, out string err)
        {
            err = null;
            ders = null;
            try
            {
                int total = (b[0] << 16) | (b[1] << 8) | b[2];
                System.Collections.Generic.List<byte[]> list = new System.Collections.Generic.List<byte[]>();
                int p = 3;
                while (p + 3 <= b.Length && p < 3 + total)
                {
                    int len = (b[p] << 16) | (b[p + 1] << 8) | b[p + 2];
                    p += 3;
                    if (p + len > b.Length) break;
                    list.Add(Slice(b, p, len));
                    p += len;
                }
                ders = list.ToArray();
                Log("cert chain total=" + total + " count=" + ders.Length);
                return ders.Length > 0;
            }
            catch (Exception e) { err = "cert parse " + e.GetType().Name; return false; }
        }

        void DumpChain(byte[][] ders)
        {
            try
            {
                if (!System.IO.Directory.Exists(DumpDir)) System.IO.Directory.CreateDirectory(DumpDir);
                for (int i = 0; i < ders.Length; i++)
                {
                    using (System.IO.FileStream fs = new System.IO.FileStream(
                        DumpDir + "\\cert" + i + ".cer", System.IO.FileMode.Create))
                        fs.Write(ders[i], 0, ders[i].Length);
                }
                Log("已 dump " + ders.Length + " 张证书到 " + DumpDir);
            }
            catch (Exception e) { Log("dump 失败 " + e.GetType().Name); }
        }

        bool ParseSKE(byte[] b, out byte[] pub, out byte[] signedPart,
                      out byte[] sig, out string err)
        {
            err = null;
            pub = null; signedPart = null; sig = null;
            try
            {
                int p = 0;
                int curveType = b[p++];
                int namedCurve = (b[p] << 8) | b[p + 1]; p += 2;
                if (curveType != 3 || namedCurve != 0x0017)
                { err = "curve " + curveType + "/" + namedCurve.ToString("x4") + " unsupported"; return false; }

                int pubLen = b[p++];
                pub = Slice(b, p, pubLen); p += pubLen;
                signedPart = Slice(b, 0, p);          // curve_type..pubkey

                int sigAlg = (b[p] << 8) | b[p + 1]; p += 2;
                int sigLen = (b[p] << 8) | b[p + 1]; p += 2;
                sig = Slice(b, p, sigLen);
                Log("ske curve=17 pub=" + pubLen + " sigalg=" + sigAlg.ToString("x4") + " sig=" + sigLen);
                return true;
            }
            catch (Exception e) { err = "ske parse " + e.GetType().Name; return false; }
        }

        // ---------------- 记录层
        void SendRecord(int type, byte[] data)
        {
            byte[] rec = new byte[5 + data.Length];
            rec[0] = (byte)type;
            rec[1] = 0x03; rec[2] = 0x03;
            rec[3] = (byte)(data.Length >> 8); rec[4] = (byte)data.Length;
            Array.Copy(data, 0, rec, 5, data.Length);
            sock.Send(rec);
        }

        void SendHandshake(byte[] msg)
        {
            transcript.Add(msg);
            SendRecord(CT_HANDSHAKE, msg);
        }

        void SendEncrypted(int type, byte[] plain)
        {
            byte[] frag = Encrypt(type, plain);
            SendRecord(type, frag);
        }

        /// <summary>GCM 的 AAD = seq || type || version || 明文长度。</summary>
        static byte[] Aad(int seq, int type, int len)
        {
            byte[] a = new byte[13];
            ulong s = (ulong)(uint)seq;
            for (int i = 0; i < 8; i++) a[i] = (byte)(s >> (8 * (7 - i)));
            a[8] = (byte)type;
            a[9] = 0x03; a[10] = 0x03;
            a[11] = (byte)(len >> 8); a[12] = (byte)len;
            return a;
        }

        byte[] Encrypt(int type, byte[] data)
        {
            if (suite == CS_ECDHE_RSA_AES128_GCM)
            {
                byte[] explicitNonce = new byte[8];
                ulong sq = (ulong)(uint)seqOut;
                for (int i = 0; i < 8; i++) explicitNonce[i] = (byte)(sq >> (8 * (7 - i)));
                seqOut++;

                byte[] nonce = new byte[12];
                Array.Copy(clientIv, 0, nonce, 0, 4);
                Array.Copy(explicitNonce, 0, nonce, 4, 8);

                byte[] gtag;
                byte[] gct = Gcm.Seal(clientKey, nonce, Aad(seqOut - 1, type, data.Length), data, out gtag);

                byte[] frag = new byte[8 + gct.Length + 16];
                Array.Copy(explicitNonce, 0, frag, 0, 8);
                Array.Copy(gct, 0, frag, 8, gct.Length);
                Array.Copy(gtag, 0, frag, 8 + gct.Length, 16);
                return frag;
            }

            byte[] mac = RecordMac(clientMacKey, seqOut, type, data);
            seqOut++;

            int padLen = (16 - ((data.Length + mac.Length + 1) % 16)) % 16;
            int total = data.Length + mac.Length + padLen + 1;
            byte[] buf = new byte[total];
            Array.Copy(data, 0, buf, 0, data.Length);
            Array.Copy(mac, 0, buf, data.Length, mac.Length);
            for (int i = 0; i < padLen + 1; i++) buf[data.Length + mac.Length + i] = (byte)padLen;

            byte[] iv = Random32_16();
            byte[] outp = new byte[16 + total];
            Array.Copy(iv, 0, outp, 0, 16);

            System.Security.Cryptography.RijndaelManaged aes = new System.Security.Cryptography.RijndaelManaged();
            aes.KeySize = 128; aes.BlockSize = 128;
            aes.Mode = System.Security.Cryptography.CipherMode.CBC;
            aes.Padding = System.Security.Cryptography.PaddingMode.None;
            aes.Key = clientKey; aes.IV = iv;
            byte[] ct = aes.CreateEncryptor().TransformFinalBlock(buf, 0, buf.Length);
            Array.Copy(ct, 0, outp, 16, ct.Length);
            return outp;
        }

        bool Decrypt(int type, byte[] frag, out byte[] plain, out string err)
        {
            err = null;
            plain = null;

            if (suite == CS_ECDHE_RSA_AES128_GCM)
            {
                if (frag.Length < 8 + 16) { err = "gcm frag too short " + frag.Length; return false; }
                byte[] en = new byte[8];
                Array.Copy(frag, 0, en, 0, 8);
                int ctLen = frag.Length - 8 - 16;
                byte[] gct = new byte[ctLen];
                Array.Copy(frag, 8, gct, 0, ctLen);
                byte[] gtag = new byte[16];
                Array.Copy(frag, 8 + ctLen, gtag, 0, 16);

                byte[] nonce = new byte[12];
                Array.Copy(serverIv, 0, nonce, 0, 4);
                Array.Copy(en, 0, nonce, 4, 8);

                byte[] gpt;
                if (!Gcm.Open(serverKey, nonce, Aad(seqIn, type, ctLen), gct, gtag, out gpt))
                { err = "GCM tag 校验失败 seq=" + seqIn; return false; }
                seqIn++;
                plain = gpt;
                return true;
            }

            if (frag.Length < 32 || (frag.Length % 16) != 0) { err = "bad frag len " + frag.Length; return false; }

            byte[] iv = Slice(frag, 0, 16);
            byte[] body = Slice(frag, 16, frag.Length - 16);

            System.Security.Cryptography.RijndaelManaged aes = new System.Security.Cryptography.RijndaelManaged();
            aes.KeySize = 128; aes.BlockSize = 128;
            aes.Mode = System.Security.Cryptography.CipherMode.CBC;
            aes.Padding = System.Security.Cryptography.PaddingMode.None;
            aes.Key = serverKey; aes.IV = iv;
            byte[] pt = aes.CreateDecryptor().TransformFinalBlock(body, 0, body.Length);

            int padLen = pt[pt.Length - 1];
            int contentLen = pt.Length - 20 - padLen - 1;
            if (contentLen < 0) { err = "bad padding"; return false; }
            byte[] content = Slice(pt, 0, contentLen);
            byte[] mac = Slice(pt, contentLen, 20);

            byte[] want = RecordMac(serverMacKey, seqIn, type, content);
            bool macOk = true;
            for (int i = 0; i < 20; i++) if (mac[i] != want[i]) { macOk = false; break; }
            if (!macOk)
            {
                Log("MAC 对不上 seq=" + seqIn + " type=" + type + " len=" + content.Length);
            }
            seqIn++;
            if (!macOk) { err = "record MAC mismatch"; return false; }

            plain = content;
            return true;
        }

        static byte[] RecordMac(byte[] key, int seq, int type, byte[] data)
        {
            return RecordMac2(key, seq, type, 0x0303, data);
        }

        static byte[] RecordMac2(byte[] key, int seq, int type, int ver, byte[] data)
        {
            byte[] hdr = new byte[13];
            ulong s = (ulong)(uint)seq;                  // 必须用 ulong，int 右移 32 位会被 masking
            for (int i = 0; i < 8; i++) hdr[i] = (byte)(s >> (8 * (7 - i)));
            hdr[8] = (byte)type;
            hdr[9] = (byte)(ver >> 8); hdr[10] = (byte)ver;
            hdr[11] = (byte)(data.Length >> 8); hdr[12] = (byte)data.Length;
            return Hmac.Hash1(key, Hmac.Cat(hdr, data));
        }

        bool ReadRecord(out int type, out byte[] data, out string err)
        {
            type = 0; data = null; err = null;
            if (!Fill(5)) { err = "eof header"; return false; }
            type = buf[bufPos];
            int ver = (buf[bufPos + 1] << 8) | buf[bufPos + 2];
            int len = (buf[bufPos + 3] << 8) | buf[bufPos + 4];
            Consume(5);

            // 记录体可能远大于内部缓冲（B 站的 JSON 单条记录 >8KB），
            // 必须按需分配、先把缓冲里剩余的吐出来再继续读 socket。
            byte[] frag = new byte[len];
            int got = 0;
            int have = bufLen - bufPos;
            if (have > 0)
            {
                int take = Math.Min(have, len);
                Array.Copy(buf, bufPos, frag, 0, take);
                bufPos += take;
                got = take;
            }
            while (got < len)
            {
                if (!WaitReadable()) { err = "read timeout"; return false; }
                int r = sock.Receive(frag, got, len - got, SocketFlags.None);
                if (r <= 0) { err = "eof body " + got + "/" + len; return false; }
                got += r;
            }

            if (type == CT_CHANGE_CIPHER_SPEC)
            {
                data = frag;
                readEncrypted = true;          // 之后所有记录都是密文
                return true;
            }
            if (!readEncrypted) { data = frag; return true; }
            if (type == CT_ALERT)
            {
                byte[] ap;
                string ae;
                if (Decrypt(type, frag, out ap, out ae)) Log("alert " + (ap.Length >= 2 ? ap[1].ToString() : "?"));
                else Log("alert decrypt fail " + ae);
                data = frag;
                return true;
            }

            byte[] plain;
            if (!Decrypt(type, frag, out plain, out err)) return false;
            data = plain;
            return true;
        }

        bool readEncrypted;

        bool Fill(int n)
        {
            while (bufLen - bufPos < n)
            {
                if (bufPos > 0) { Array.Copy(buf, bufPos, buf, 0, bufLen - bufPos); bufLen -= bufPos; bufPos = 0; }
                if (!WaitReadable()) return false;          // 超时当断开，绝不无限等
                int r = sock.Receive(buf, bufLen, buf.Length - bufLen, SocketFlags.None);
                if (r <= 0) return false;
                bufLen += r;
            }
            return true;
        }

        /// <summary>等可读，最多 ReadTimeoutMs。CF 的 Socket 没有 ReceiveTimeout，只能 Poll。</summary>
        bool WaitReadable()
        {
            if (sock == null) return false;
            try { return sock.Poll(ReadTimeoutMs * 1000, SelectMode.SelectRead); }
            catch { return false; }
        }

        void Consume(int n) { bufPos += n; }

        // ---------------- 应用数据
        public void SendApp(byte[] data) { SendEncrypted(CT_APPDATA, data); }

        /// <summary>
        /// 读一个完整 HTTP 响应（按 Content-Length / chunked 结束符判断），
        /// 这样连接才能留着复用。返回响应体。
        /// </summary>
        public byte[] ReadHttpResponse(out int status, out string err)
        {
            status = 0;
            err = null;
            System.Collections.Generic.List<byte> all = new System.Collections.Generic.List<byte>();
            bool headerDone = false;
            long contentLength = -1;
            bool chunked = false;
            int bodyStart = 0;

            while (true)
            {
                int type; byte[] d; string e2;
                if (!ReadRecord(out type, out d, out e2))
                {
                    if (e2 != null && e2.StartsWith("eof")) break;
                    err = e2; return null;
                }
                if (type == CT_ALERT) break;
                if (type != CT_APPDATA || d == null || d.Length == 0) continue;
                all.AddRange(d);

                byte[] arr = all.ToArray();
                if (!headerDone)
                {
                    int he = -1;
                    for (int i = 0; i + 3 < arr.Length; i++)
                        if (arr[i] == 13 && arr[i + 1] == 10 && arr[i + 2] == 13 && arr[i + 3] == 10) { he = i; break; }
                    if (he < 0) continue;
                    string head = System.Text.Encoding.ASCII.GetString(arr, 0, he);
                    LastSetCookies.Clear();
                    {
                        string[] hl = head.Split('\n');
                        for (int hi = 0; hi < hl.Length; hi++)
                        {
                            string line = hl[hi].Trim();
                            if (line.Length > 11 && line.ToLower().StartsWith("set-cookie:"))
                                LastSetCookies.Add(line.Substring(11).Trim());
                        }
                    }
                    int sp = head.IndexOf(' ');
                    if (sp > 0 && sp + 4 <= head.Length) status = ParseInt(head.Substring(sp + 1, 3));
                    chunked = head.ToLower().IndexOf("transfer-encoding: chunked") >= 0;
                    int cl = head.IndexOf("Content-Length:");
                    if (cl >= 0)
                    {
                        int pp = cl + 15;
                        while (pp < head.Length && head[pp] == ' ') pp++;
                        long v = 0;
                        while (pp < head.Length && head[pp] >= '0' && head[pp] <= '9') { v = v * 10 + (head[pp] - '0'); pp++; }
                        contentLength = v;
                    }
                    headerDone = true;
                    bodyStart = he + 4;
                }

                int bodyLen = arr.Length - bodyStart;
                if (chunked)
                {
                    // 结束标志 0\r\n\r\n
                    if (bodyLen >= 5
                        && arr[arr.Length - 5] == '0'
                        && arr[arr.Length - 4] == 13 && arr[arr.Length - 3] == 10
                        && arr[arr.Length - 2] == 13 && arr[arr.Length - 1] == 10) break;
                }
                else if (contentLength >= 0 && bodyLen >= contentLength) break;
            }

            if (!headerDone) { err = "响应头不完整"; return null; }
            byte[] full = all.ToArray();
            byte[] body = new byte[full.Length - bodyStart];
            Array.Copy(full, bodyStart, body, 0, body.Length);
            if (chunked) body = DechunkBytes(body);
            return body;
        }

        /// <summary>解 chunked 编码。</summary>
        static byte[] DechunkBytes(byte[] buf)
        {
            System.Collections.Generic.List<byte> outp = new System.Collections.Generic.List<byte>();
            int pos = 0;
            while (pos < buf.Length)
            {
                int lineEnd = pos;
                while (lineEnd + 1 < buf.Length && !(buf[lineEnd] == 13 && buf[lineEnd + 1] == 10)) lineEnd++;
                if (lineEnd + 1 >= buf.Length) break;
                int sz = 0, digits = 0;
                for (int i = pos; i < lineEnd; i++)
                {
                    byte c = buf[i]; int dv;
                    if (c >= '0' && c <= '9') dv = c - '0';
                    else if (c >= 'a' && c <= 'f') dv = c - 'a' + 10;
                    else if (c >= 'A' && c <= 'F') dv = c - 'A' + 10;
                    else break;
                    sz = sz * 16 + dv; digits++;
                }
                if (digits == 0) break;
                pos = lineEnd + 2;
                if (sz == 0) break;
                if (pos + sz > buf.Length) sz = buf.Length - pos;
                for (int i = 0; i < sz; i++) outp.Add(buf[pos + i]);
                pos += sz + 2;
            }
            return outp.ToArray();
        }

        static int ParseInt3(string s)
        {
            int v = 0;
            for (int i = 0; i < s.Length; i++) { if (s[i] < '0' || s[i] > '9') break; v = v * 10 + (s[i] - '0'); }
            return v;
        }

        static int ParseInt(string s) { return ParseInt3(s); }

        public bool Alive
        {
            get
            {
                if (sock == null) return false;
                try
                {
                    // 有数据可读但长度为 0 => 对端已关；抛异常 => 连接坏了
                    if (sock.Poll(0, SelectMode.SelectRead)) return sock.Available > 0;
                    return true;
                }
                catch { return false; }
            }
        }

        /// <summary>下载到文件（边收边写，不占内存）。用于 CDN 的 MP4 直链。</summary>
        public bool GetToFile(string host, int port, string pathAndQuery, string referer,
                              string file, OutProgress cb, out long total, out string err)
        {
            total = 0;
            err = null;
            if (!Connect(host, port, out err)) return false;

            string req = "GET " + pathAndQuery + " HTTP/1.1\r\n"
                       + "Host: " + host + "\r\n"
                       + "User-Agent: " + WebConst.UA + "\r\n"
                       + "Referer: " + referer + "\r\n"
                       + "Accept: */*\r\n"
                       + "Accept-Encoding: identity\r\n"
                       + "Connection: close\r\n\r\n";
            SendApp(System.Text.Encoding.ASCII.GetBytes(req));

            bool headerDone = false;
            bool chunked = false;
            long contentLength = -1;
            long written = 0;
            byte[] pending = new byte[0];

            using (System.IO.FileStream fs = new System.IO.FileStream(file, System.IO.FileMode.Create))
            {
                while (true)
                {
                    int type; byte[] d; string e2;
                    if (!ReadRecord(out type, out d, out e2))
                    {
                        if (e2 != null && e2.StartsWith("eof")) break;
                        err = e2; return false;
                    }
                    if (type == CT_ALERT) break;
                    if (type != CT_APPDATA || d == null || d.Length == 0) continue;

                    byte[] data;
                    if (!headerDone)
                    {
                        // 拼起来找响应头结尾
                        byte[] merged = new byte[pending.Length + d.Length];
                        Array.Copy(pending, merged, pending.Length);
                        Array.Copy(d, 0, merged, pending.Length, d.Length);

                        int he = -1;
                        for (int i = 0; i + 3 < merged.Length; i++)
                            if (merged[i] == 13 && merged[i + 1] == 10 && merged[i + 2] == 13 && merged[i + 3] == 10)
                            { he = i; break; }
                        if (he < 0) { pending = merged; continue; }

                        string head = System.Text.Encoding.ASCII.GetString(merged, 0, he);
                        Log("cdn " + head.Substring(0, Math.Min(head.Length, 60)).Replace("\r\n", " "));
                        chunked = head.ToLower().IndexOf("transfer-encoding: chunked") >= 0;
                        int cl = head.IndexOf("Content-Length:");
                        if (cl >= 0)
                        {
                            int pp = cl + 15;
                            while (pp < head.Length && head[pp] == ' ') pp++;
                            long v = 0;
                            while (pp < head.Length && head[pp] >= '0' && head[pp] <= '9') { v = v * 10 + (head[pp] - '0'); pp++; }
                            contentLength = v;
                        }
                        total = contentLength;
                        headerDone = true;
                        data = new byte[merged.Length - he - 4];
                        Array.Copy(merged, he + 4, data, 0, data.Length);
                        pending = new byte[0];
                    }
                    else data = d;

                    if (chunked)
                    {
                        // 简化处理：按块解析，块不跨记录时最稳；跨记录时保留残余
                        byte[] merged = new byte[pending.Length + data.Length];
                        Array.Copy(pending, merged, pending.Length);
                        Array.Copy(data, 0, merged, pending.Length, data.Length);
                        int pos = 0;
                        while (pos < merged.Length)
                        {
                            int lineEnd = pos;
                            while (lineEnd + 1 < merged.Length && !(merged[lineEnd] == 13 && merged[lineEnd + 1] == 10)) lineEnd++;
                            if (lineEnd + 1 >= merged.Length) break;
                            int sz = 0, digits = 0;
                            for (int i = pos; i < lineEnd; i++)
                            {
                                byte c = merged[i]; int dv;
                                if (c >= '0' && c <= '9') dv = c - '0';
                                else if (c >= 'a' && c <= 'f') dv = c - 'a' + 10;
                                else if (c >= 'A' && c <= 'F') dv = c - 'A' + 10;
                                else break;
                                sz = sz * 16 + dv; digits++;
                            }
                            if (digits == 0) break;
                            pos = lineEnd + 2;
                            if (sz == 0) { pos = merged.Length; break; }
                            if (pos + sz + 2 > merged.Length) break;   // 块不完整，留到下次
                            fs.Write(merged, pos, sz);
                            written += sz;
                            pos += sz + 2;
                        }
                        pending = new byte[merged.Length - pos];
                        Array.Copy(merged, pos, pending, 0, pending.Length);
                    }
                    else
                    {
                        fs.Write(data, 0, data.Length);
                        written += data.Length;
                    }

                    if (cb != null) cb(written, contentLength);
                    if (!chunked && contentLength > 0 && written >= contentLength) break;
                }
            }

            total = written;
            if (written == 0) { err = "下载到 0 字节"; return false; }
            return true;
        }

        public delegate void OutProgress(long got, long total);

        /// <summary>一直读到对端关闭（配合 Connection: close 用），返回拼好的明文。</summary>
        public byte[] ReadAll(out string err)
        {
            err = null;
            System.Collections.Generic.List<byte> all = new System.Collections.Generic.List<byte>();
            while (true)
            {
                int type;
                byte[] d;
                string e2;
                if (!ReadRecord(out type, out d, out e2))
                {
                    if (e2 != null && e2.StartsWith("eof")) break;   // 正常结束
                    err = e2;
                    return null;
                }
                if (type == CT_ALERT) break;
                if (type == CT_APPDATA && d != null && d.Length > 0) all.AddRange(d);
                if (type == CT_HANDSHAKE) continue;
            }
            return all.ToArray();
        }

        public byte[] ReadApp(out string err)
        {
            err = null;
            int type; byte[] d;
            if (!ReadRecord(out type, out d, out err)) return null;
            if (type != CT_APPDATA) { err = "expect appdata, got " + type; return null; }
            return d;
        }

        public void Close()
        {
            try { if (sock != null) sock.Close(); } catch { }
            sock = null;
        }

        // ---------------- 工具
        static string AlertName(int d)
        {
            switch (d)
            {
                case 0: return "close_notify";
                case 10: return "unexpected_message";
                case 20: return "bad_record_mac";
                case 22: return "record_overflow";
                case 40: return "handshake_failure";
                case 42: return "bad_certificate";
                case 43: return "unsupported_certificate";
                case 44: return "certificate_revoked";
                case 45: return "certificate_expired";
                case 46: return "certificate_unknown";
                case 47: return "illegal_parameter";
                case 48: return "unknown_ca";
                case 49: return "access_denied";
                case 50: return "decode_error";
                case 51: return "decrypt_error";
                case 70: return "protocol_version";
                case 71: return "insufficient_security";
                case 80: return "internal_error";
                case 90: return "user_canceled";
                case 100: return "no_renegotiation";
                case 109: return "missing_extension";
                case 110: return "unsupported_extension";
                case 112: return "unrecognized_name";
                case 120: return "no_application_protocol";
                default: return "desc" + d;
            }
        }

        static byte[] Slice(byte[] b, int off, int len)
        {
            byte[] r = new byte[len];
            Array.Copy(b, off, r, 0, len);
            return r;
        }

        static byte[] Random32()
        {
            byte[] b = new byte[32];
            new System.Security.Cryptography.RNGCryptoServiceProvider().GetBytes(b);
            return b;
        }

        static byte[] Random32_16()
        {
            byte[] b = new byte[16];
            new System.Security.Cryptography.RNGCryptoServiceProvider().GetBytes(b);
            return b;
        }

        public static string ToHex(byte[] b)
        {
            StringBuilder sb = new StringBuilder();
            foreach (byte x in b) sb.Append(x.ToString("x2"));
            return sb.ToString();
        }

        static string Sha1Hex(byte[] der)
        {
            byte[] h = new System.Security.Cryptography.SHA1CryptoServiceProvider().ComputeHash(der);
            StringBuilder sb = new StringBuilder();
            foreach (byte x in h) sb.Append(x.ToString("X2"));
            return sb.ToString();
        }
    }
}
