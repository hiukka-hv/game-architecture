using System;
using System.Collections.Generic;
using System.Text;
using UnityArchitect.Systems.PlayerProgress;

namespace UnityArchitect.Platforms.Unity.PlayerProgress
{
    /// <summary>Verifies complete observations using the same envelope protocol as ordinary cloud reads.</summary>
    public sealed class UnityCloudSaveProgressSnapshotDecoder
    {
        private readonly int _maximumReadBytes;
        private readonly UnityCloudSaveEnvelopeCodec _codec;

        public UnityCloudSaveProgressSnapshotDecoder(UnityCloudSaveCapacityOptions options)
        {
            _maximumReadBytes = (options ?? throw new ArgumentNullException(nameof(options))).MaximumReadBytes;
            _codec = new UnityCloudSaveEnvelopeCodec(options);
        }

        internal UnityCloudSaveProgressSnapshotDecoder(UnityCloudSaveEnvelopeCodec codec)
        {
            _codec = codec;
            // The native reader already enforced its captured aggregate wire budget.
            _maximumReadBytes = int.MaxValue;
        }

        public PlayerProgressCloudReadResult Decode(PlayerProgressProfile profile,
            IReadOnlyList<Entry> entries)
        {
            if (profile == null || profile.Kind != PlayerProgressProfileKind.Player || entries == null)
            {
                throw new ArgumentException("A player profile and complete observation are required.");
            }
            try
            {
                if (entries.Count > 16)
                {
                    return Failure(profile, PlayerProgressCloudReadStatus.LimitExceeded);
                }
                long bytes = 0;
                HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
                List<PlayerProgressCloudCandidate> candidates = new List<PlayerProgressCloudCandidate>();
                foreach (Entry entry in entries)
                {
                    if (entry == null || string.IsNullOrWhiteSpace(entry.WriteLock) ||
                        entry.WriteLock.Length > 256 || entry.Payload == null || !keys.Add(entry.Key))
                    {
                        return Failure(profile, PlayerProgressCloudReadStatus.InvalidData);
                    }
                    bytes += new UTF8Encoding(false, true).GetByteCount(entry.Payload);
                    if (bytes > _maximumReadBytes)
                    {
                        return Failure(profile, PlayerProgressCloudReadStatus.LimitExceeded);
                    }
                    UnityCloudSaveEnvelopeCodec.Result decoded = _codec.Decode(profile, entry.Key, entry.Payload);
                    if (decoded.State != UnityCloudSaveEnvelopeCodec.Status.Succeeded)
                    {
                        return Failure(profile, Map(decoded.State));
                    }
                    UnityCloudSaveEnvelopeCodec.Envelope value = decoded.Value;
                    PlayerProgressCloudReference reference = new PlayerProgressCloudReference(value.ProfileKey,
                        value.CandidateId, value.Snapshot.Id, value.ContentHash, entry.WriteLock);
                    candidates.Add(new PlayerProgressCloudCandidate(reference, value.OperationId,
                        value.Snapshot, value.Parents, value.Selections));
                }
                return new PlayerProgressCloudReadResult(profile, entries.Count == 0
                    ? PlayerProgressCloudReadStatus.ObservedEmpty : PlayerProgressCloudReadStatus.ObservedCandidates,
                    candidates);
            }
            catch (Exception)
            {
                return Failure(profile, PlayerProgressCloudReadStatus.InvalidData);
            }
        }

        private static PlayerProgressCloudReadResult Failure(PlayerProgressProfile profile,
            PlayerProgressCloudReadStatus status)
            => new PlayerProgressCloudReadResult(profile, status, Array.Empty<PlayerProgressCloudCandidate>());

        private static PlayerProgressCloudReadStatus Map(UnityCloudSaveEnvelopeCodec.Status status)
        {
            switch (status)
            {
                case UnityCloudSaveEnvelopeCodec.Status.IdentityMismatch:
                    return PlayerProgressCloudReadStatus.IdentityMismatch;
                case UnityCloudSaveEnvelopeCodec.Status.UnsupportedVersion:
                    return PlayerProgressCloudReadStatus.UnsupportedVersion;
                case UnityCloudSaveEnvelopeCodec.Status.LimitExceeded:
                    return PlayerProgressCloudReadStatus.LimitExceeded;
                default:
                    return PlayerProgressCloudReadStatus.InvalidData;
            }
        }

        public sealed class Entry
        {
            public Entry(string key, string writeLock, string payload)
            {
                Key = key;
                WriteLock = writeLock;
                Payload = payload;
            }

            public string Key { get; }
            public string WriteLock { get; }
            public string Payload { get; }
        }
    }
}
