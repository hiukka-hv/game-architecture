using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace UnityArchitect.Systems.PlayerProgress
{
    public sealed class PlayerProgressProfile
    {
        public string EnvironmentId { get; }
        public string Authority { get; }
        public string SubjectId { get; }
        public PlayerProgressProfileKind Kind { get; }
        public string StorageKey { get; }

        public PlayerProgressProfile(
            string environmentId,
            string authority,
            string subjectId,
            PlayerProgressProfileKind kind)
        {
            EnvironmentId = RequireIdentifier(environmentId, nameof(environmentId));
            Authority = RequireIdentifier(authority, nameof(authority));
            SubjectId = RequireIdentifier(subjectId, nameof(subjectId));
            if (!Enum.IsDefined(typeof(PlayerProgressProfileKind), kind))
            {
                throw new ArgumentOutOfRangeException(nameof(kind));
            }
            Kind = kind;

            // Length prefixes prevent separator ambiguity; strict UTF-8 rejects lossy surrogate conversion.
            string identity = "v1|" + ((int)kind).ToString(CultureInfo.InvariantCulture) + "|" +
                Encode(EnvironmentId) + Encode(Authority) + Encode(SubjectId);
            byte[] bytes = new UTF8Encoding(false, true).GetBytes(identity);
            using (SHA256 hash = SHA256.Create())
            {
                byte[] digest = hash.ComputeHash(bytes);
                StringBuilder key = new StringBuilder("player-progress-v1-", 83);
                foreach (byte value in digest)
                {
                    key.Append(value.ToString("x2", CultureInfo.InvariantCulture));
                }
                StorageKey = key.ToString();
            }
        }

        private static string Encode(string value)
        {
            return value.Length.ToString(CultureInfo.InvariantCulture) + ":" + value;
        }

        private static string RequireIdentifier(string value, string parameter)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > 512 ||
                !string.Equals(value, value.Trim(), StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    "Identity must be nonblank, unpadded and at most 512 characters.", parameter);
            }
            return value;
        }
    }
}
