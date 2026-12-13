using System;
using System.Runtime.InteropServices;

namespace OldBiliRetro
{
    /// <summary>
    /// 查设备证书库里到底装没装我们要的三张证书。
    /// 光看错误码 12045 只能知道"不信任"，看不出是没装、装错存储还是链建不起来。
    /// </summary>
    public static class Certs
    {
        const int CERT_FIND_HASH = 0x10000;
        const int ENC = 0x00000001 | 0x00010000; // X509_ASN_ENCODING | PKCS_7_ASN_ENCODING

        [StructLayout(LayoutKind.Sequential)]
        struct CRYPT_HASH_BLOB
        {
            public int cbData;
            public IntPtr pbData;
        }

        [DllImport("coredll.dll", SetLastError = true)]
        static extern IntPtr CertOpenSystemStore(IntPtr hProv, string szSubsystemProtocol);

        [DllImport("coredll.dll", SetLastError = true)]
        static extern IntPtr CertFindCertificateInStore(IntPtr hCertStore, int dwCertEncodingType,
            int dwFindFlags, int dwFindType, ref CRYPT_HASH_BLOB pvFindPara, IntPtr pPrevCertContext);

        [DllImport("coredll.dll", SetLastError = true)]
        static extern bool CertCloseStore(IntPtr hCertStore, int dwFlags);

        // SHA-1 指纹（十六进制），来自本地导出的 DER
        public const string RootCA = "B1BC968BD4F49D622AA89A81F2150152A41D829C";
        public const string RootR3 = "D69B561148F01C77C54578C10926DF5B856976AD";
        public const string Ca2018 = "DFE83023062B997682708B4EAB8E819AFF5D9775";

        static bool Has(string store, string hex)
        {
            IntPtr h = IntPtr.Zero;
            IntPtr ctx = IntPtr.Zero;
            IntPtr mem = IntPtr.Zero;
            try
            {
                byte[] hash = HexToBytes(hex);
                mem = Marshal.AllocHGlobal(hash.Length);
                Marshal.Copy(hash, 0, mem, hash.Length);
                CRYPT_HASH_BLOB blob = new CRYPT_HASH_BLOB();
                blob.cbData = hash.Length;
                blob.pbData = mem;

                h = CertOpenSystemStore(IntPtr.Zero, store);
                if (h == IntPtr.Zero) return false;
                ctx = CertFindCertificateInStore(h, ENC, 0, CERT_FIND_HASH, ref blob, IntPtr.Zero);
                return ctx != IntPtr.Zero;
            }
            catch { return false; }
            finally
            {
                if (h != IntPtr.Zero) { try { CertCloseStore(h, 0); } catch { } }
                if (mem != IntPtr.Zero) { try { Marshal.FreeHGlobal(mem); } catch { } }
            }
        }

        public static string Report()
        {
            bool rootCA = Has("ROOT", RootCA);
            bool rootR3 = Has("ROOT", RootR3);
            bool caRoot = Has("ROOT", Ca2018);
            bool caCa = Has("CA", Ca2018);
            return "certs ROOT[rootCA=" + B(rootCA) + " r3=" + B(rootR3) + " ca2018=" + B(caRoot)
                 + "] CA[ca2018=" + B(caCa) + "]";
        }

        static string B(bool b) { return b ? "Y" : "N"; }

        static byte[] HexToBytes(string hex)
        {
            byte[] b = new byte[hex.Length / 2];
            for (int i = 0; i < b.Length; i++)
                b[i] = (byte)Convert.ToInt32(hex.Substring(i * 2, 2), 16);
            return b;
        }
    }
}
