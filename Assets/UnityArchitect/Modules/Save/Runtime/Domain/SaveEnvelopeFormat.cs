
using System;
using System.Security.Cryptography;

namespace UnityArchitect.Systems.Save
{
    public static class SaveEnvelopeFormat
    {
        public const int Legacy = 1;
        public const int Current = 2;

        public static bool IsSupported(int formatVersion)
        {
            return formatVersion == Legacy ||
                   formatVersion == Current;
        }

        /// <summary>Computes the Base64 SHA-256 checksum stored in current-format envelopes.</summary>
        public static string ComputeChecksum(byte[] payload)
        {
            if (payload == null)
            {
                throw new ArgumentNullException(nameof(payload));
            }

            using (SHA256 sha256 = SHA256.Create())
            {
                return Convert.ToBase64String(sha256.ComputeHash(payload));
            }
        }
    }
}
