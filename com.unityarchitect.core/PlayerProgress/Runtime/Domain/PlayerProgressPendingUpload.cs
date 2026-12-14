using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace UnityArchitect.Systems.PlayerProgress
{
    /// <summary>
    /// Frozen upload bytes, separate from later local checkpoints. Envelope semantics belong to the codec.
    /// </summary>
    public sealed class PlayerProgressPendingUpload
    {
        public const int MaximumEnvelopeBytes = 128 * 1024;
        private readonly byte[] _envelope;
        private readonly int _maximumEnvelopeBytes;

        internal PlayerProgressPendingUpload(string profileKey, string candidateId, string operationId,
            string snapshotId, long revision, byte[] envelope, PlayerProgressCloudReference expectedReference,
            PlayerProgressUploadState state, int maximumEnvelopeBytes = MaximumEnvelopeBytes)
        {
            PlayerProgressCloudReference.RequireId(candidateId, nameof(candidateId));
            PlayerProgressCloudReference.RequireId(operationId, nameof(operationId));
            PlayerProgressCloudReference.RequireId(snapshotId, nameof(snapshotId));
            if (revision < 1 || !Enum.IsDefined(typeof(PlayerProgressUploadState), state))
            {
                throw new ArgumentException("Invalid upload revision or state.");
            }
            if (expectedReference != null && (expectedReference.ProfileKey != profileKey ||
                expectedReference.CandidateId != candidateId || expectedReference.SnapshotId == snapshotId))
            {
                throw new ArgumentException("Update reference belongs to another profile, candidate or snapshot.");
            }
            _envelope = CopyEnvelope(envelope, maximumEnvelopeBytes);
            _maximumEnvelopeBytes = maximumEnvelopeBytes;
            // Strict UTF-8 keeps the hash tied to bytes that the eventual text transport can preserve.
            new UTF8Encoding(false, true).GetCharCount(_envelope);
            using (SHA256 hash = SHA256.Create())
            {
                StringBuilder encoded = new StringBuilder(64);
                foreach (byte value in hash.ComputeHash(_envelope))
                {
                    encoded.Append(value.ToString("x2", CultureInfo.InvariantCulture));
                }
                ContentHash = encoded.ToString();
            }
            ProfileKey = profileKey;
            CandidateId = candidateId;
            OperationId = operationId;
            SnapshotId = snapshotId;
            Revision = revision;
            ExpectedReference = expectedReference;
            State = state;
        }

        public string ProfileKey { get; }
        public string CandidateId { get; }
        public string OperationId { get; }
        public string SnapshotId { get; }
        public long Revision { get; }
        public string ContentHash { get; }
        public int EnvelopeSize => _envelope.Length;
        public PlayerProgressCloudReference ExpectedReference { get; }
        public bool IsCreate => ExpectedReference == null;
        public PlayerProgressUploadState State { get; }

        public byte[] CopyEnvelope()
        {
            return (byte[])_envelope.Clone();
        }

        internal PlayerProgressPendingUpload WithState(PlayerProgressUploadState state)
        {
            return new PlayerProgressPendingUpload(ProfileKey, CandidateId, OperationId, SnapshotId, Revision,
                _envelope, ExpectedReference, state, _maximumEnvelopeBytes);
        }

        internal bool MatchesPayload(PlayerProgressCloudReference reference)
        {
            return reference != null && ProfileKey == reference.ProfileKey && CandidateId == reference.CandidateId &&
                SnapshotId == reference.SnapshotId && ContentHash == reference.ContentHash;
        }

        internal static byte[] CopyEnvelope(byte[] envelope, int maximumEnvelopeBytes = MaximumEnvelopeBytes)
        {
            if (maximumEnvelopeBytes < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumEnvelopeBytes));
            }
            if (envelope == null || envelope.Length == 0)
            {
                throw new ArgumentException("Upload envelope must not be empty.", nameof(envelope));
            }
            if (envelope.Length > maximumEnvelopeBytes)
            {
                throw new PlayerProgressCapacityExceededException(
                    PlayerProgressCapacityKind.PendingEnvelope, maximumEnvelopeBytes);
            }
            return (byte[])envelope.Clone();
        }
    }
}
