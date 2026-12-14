using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.PlayerProgress
{
    /// <summary>Failure cannot carry partially usable candidates or masquerade as an empty cloud.</summary>
    public sealed class PlayerProgressCloudReadResult
    {
        public PlayerProgressCloudReadResult(PlayerProgressProfile profile, PlayerProgressCloudReadStatus status,
            IEnumerable<PlayerProgressCloudCandidate> candidates)
        {
            Profile = profile ?? throw new ArgumentNullException(nameof(profile));
            if (profile.Kind != PlayerProgressProfileKind.Player)
            {
                throw new ArgumentException("Cloud observations require a player profile.", nameof(profile));
            }
            if (!Enum.IsDefined(typeof(PlayerProgressCloudReadStatus), status))
            {
                throw new ArgumentOutOfRangeException(nameof(status));
            }
            if (candidates == null)
            {
                throw new ArgumentNullException(nameof(candidates));
            }
            List<PlayerProgressCloudCandidate> captured = new List<PlayerProgressCloudCandidate>();
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (PlayerProgressCloudCandidate candidate in candidates)
            {
                if (status != PlayerProgressCloudReadStatus.ObservedCandidates || candidate == null ||
                    candidate.Reference.ProfileKey != profile.StorageKey || !ids.Add(candidate.Reference.CandidateId))
                {
                    throw new ArgumentException("Only successful, unique, same-profile candidates are allowed.",
                        nameof(candidates));
                }
                captured.Add(candidate);
            }
            if (status == PlayerProgressCloudReadStatus.ObservedCandidates && captured.Count == 0)
            {
                throw new ArgumentException("ObservedCandidates requires at least one candidate.", nameof(candidates));
            }
            Status = status;
            Candidates = captured.AsReadOnly();
        }

        public PlayerProgressProfile Profile { get; }
        public PlayerProgressCloudReadStatus Status { get; }
        public IReadOnlyList<PlayerProgressCloudCandidate> Candidates { get; }
    }
}
