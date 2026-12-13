using System;

namespace OldBiliRetro.Crypto
{
    /// <summary>
    /// RSA PKCS#1 v1.5 验签（只支持 SHA-256 digest，TLS 握手够用）。
    /// 只做公钥运算：m = s^e mod n，然后检查 00 01 FF..FF 00 || DigestInfo || hash。
    /// </summary>
    public static class Rsa
    {
        // DigestInfo 前缀：SEQUENCE { SEQUENCE { OID sha256, NULL }, OCTET STRING(32) }
        public static readonly byte[] Sha256Prefix = {
            0x30,0x31,0x30,0x0d,0x06,0x09,0x60,0x86,0x48,0x01,0x65,0x03,0x04,0x02,0x01,0x05,0x00,0x04,0x20
        };

        public static readonly byte[] Sha384Prefix = {
            0x30,0x41,0x30,0x0d,0x06,0x09,0x60,0x86,0x48,0x01,0x65,0x03,0x04,0x02,0x02,0x05,0x00,0x04,0x30
        };
        public static readonly byte[] Sha512Prefix = {
            0x30,0x51,0x30,0x0d,0x06,0x09,0x60,0x86,0x48,0x01,0x65,0x03,0x04,0x02,0x03,0x05,0x00,0x04,0x40
        };

        public static bool VerifySha256(byte[] modulus, byte[] exponent, byte[] signature, byte[] hash32)
        {
            return Verify(modulus, exponent, signature, hash32, Sha256Prefix);
        }

        /// <summary>通用验签：hash 长度和 DigestInfo 前缀由调用方给。</summary>
        public static bool Verify(byte[] modulus, byte[] exponent, byte[] signature, byte[] hash, byte[] prefix)
        {
            if (modulus == null || exponent == null || signature == null || hash == null) return false;

            uint[] n = BigNum.FromBytes(modulus);
            uint[] e = BigNum.FromBytes(exponent);
            uint[] s = BigNum.FromBytes(signature);
            if (BigNum.Cmp(s, n) >= 0) return false;

            uint[] m = BigNum.ModExpMont(s, e, n);
            byte[] em = BigNum.ToBytes(m, modulus.Length);

            int padded = prefix.Length + hash.Length;
            if (em.Length < padded + 11) return false;
            if (em[0] != 0x00 || em[1] != 0x01) return false;

            int sep = -1;
            for (int i = 2; i < em.Length; i++)
            {
                if (em[i] == 0x00) { sep = i; break; }
                if (em[i] != 0xFF) return false;
            }
            if (sep < 10) return false;
            if (em.Length - sep - 1 != padded) return false;

            for (int i = 0; i < prefix.Length; i++)
                if (em[sep + 1 + i] != prefix[i]) return false;
            for (int i = 0; i < hash.Length; i++)
                if (em[sep + 1 + prefix.Length + i] != hash[i]) return false;
            return true;
        }
    }
}
