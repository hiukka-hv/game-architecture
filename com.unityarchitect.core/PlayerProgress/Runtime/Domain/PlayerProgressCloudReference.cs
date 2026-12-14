using System;

namespace UnityArchitect.Systems.PlayerProgress
{
    /// <summary>
    /// An exact provider version bound to one profile and candidate; never an authentication credential.
    /// </summary>
    public sealed class PlayerProgressCloudReference
    {
        public PlayerProgressCloudReference(string profileKey, string candidateId, string snapshotId,
            string contentHash, string writeLock)
        {
            const string prefix = "player-progress-v1-";
            if (profileKey == null || !profileKey.StartsWith(prefix, StringComparison.Ordinal) ||
                !IsHex(profileKey.Substring(prefix.Length), 64))
            {
                throw new ArgumentException("A player progress profile key is required.", nameof(profileKey));
            }
            RequireId(candidateId, nameof(candidateId));
            RequireId(snapshotId, nameof(snapshotId));
            if (!IsHex(contentHash, 64))
            {
                throw new ArgumentException("A lowercase SHA-256 hash is required.", nameof(contentHash));
            }
            if (string.IsNullOrWhiteSpace(writeLock) || writeLock.Length > 4096)
            {
                throw new ArgumentException("A bounded provider write lock is required.", nameof(writeLock));
            }
            ProfileKey = profileKey;
            CandidateId = candidateId;
            SnapshotId = snapshotId;
            ContentHash = contentHash;
            WriteLock = writeLock;
        }

        public string ProfileKey { get; }
        public string CandidateId { get; }
        public string SnapshotId { get; }
        public string ContentHash { get; }
        public string WriteLock { get; }

        internal bool Matches(PlayerProgressCloudReference other)
        {
            return other != null && ProfileKey == other.ProfileKey && CandidateId == other.CandidateId &&
                SnapshotId == other.SnapshotId && ContentHash == other.ContentHash && WriteLock == other.WriteLock;
        }

        internal static void RequireId(string value, string parameter)
        {
            if (!IsHex(value, 32) || !Guid.TryParseExact(value, "N", out Guid id) || id == Guid.Empty)
            {
                throw new ArgumentException("A nonempty lowercase GUID in N format is required.", parameter);
            }
        }

        private static bool IsHex(string value, int length)
        {
            if (value == null || value.Length != length)
            {
                return false;
            }
            foreach (char character in value)
            {
                if (!((character >= '0' && character <= '9') || (character >= 'a' && character <= 'f')))
                {
                    return false;
                }
            }
            return true;
        }
    }
}
