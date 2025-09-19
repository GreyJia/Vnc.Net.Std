using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace Vnc.Net.Std
{
    internal class EncryptHelper
    {
        internal static byte[] EncryptChallenge(string password, byte[] challenge)
        {
            using (var des = new DESCryptoServiceProvider())
            {
                des.Padding = PaddingMode.None;
                des.Mode = CipherMode.ECB;
                var key = new byte[8];
                // https://www.cl.cam.ac.uk/~am21/hakmemc.html
                Encoding.ASCII.GetBytes(password).Take(8).Select(b => (byte)((b * 0x0202020202 & 0x010884422010) % 1023)).ToArray().CopyTo(key, 0);
                using (var enc = des.CreateEncryptor(key, null))
                {
                    var response = new byte[16];
                    enc.TransformBlock(challenge, 0, challenge.Length, response, 0);
                    return response;
                }
            }
        }
    }
}
