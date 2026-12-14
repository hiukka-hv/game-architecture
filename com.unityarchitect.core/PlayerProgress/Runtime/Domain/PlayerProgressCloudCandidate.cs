using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.PlayerProgress
{
    /// <summary>
    /// An immutable observed version. The adapter verifies encoded content and hash before construction;
    /// the Game still validates section schemas and chooses whether to load it. This is not upload approval.
    /// </summary>
    public sealed class PlayerProgressCloudCandidate
    {
        public PlayerProgressCloudCandidate(PlayerProgressCloudReference reference, string operationId,
            PlayerProgressSnapshot snapshot, IEnumerable<PlayerProgressCloudReference> parents,
            IEnumerable<PlayerProgressCloudReference> selections)
        {
            Reference = reference ?? throw new ArgumentNullException(nameof(reference));
            Snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
            PlayerProgressCloudReference.RequireId(operationId, nameof(operationId));
            if (reference.SnapshotId != snapshot.Id)
            {
                throw new ArgumentException("The reference must identify this snapshot.", nameof(reference));
            }
            HashSet<string> identities = new HashSet<string>(StringComparer.Ordinal);
            Parents = Capture(parents, reference, identities, nameof(parents));
            Selections = Capture(selections, reference, identities, nameof(selections));
            OperationId = operationId;
        }

        public PlayerProgressCloudReference Reference { get; }
        public string OperationId { get; }
        public PlayerProgressSnapshot Snapshot { get; }
        public IReadOnlyList<PlayerProgressCloudReference> Parents { get; }
        public IReadOnlyList<PlayerProgressCloudReference> Selections { get; }

        private static IReadOnlyList<PlayerProgressCloudReference> Capture(
            IEnumerable<PlayerProgressCloudReference> values, PlayerProgressCloudReference current,
            HashSet<string> identities, string parameter)
        {
            if (values == null)
            {
                throw new ArgumentNullException(parameter);
            }
            List<PlayerProgressCloudReference> captured = new List<PlayerProgressCloudReference>();
            foreach (PlayerProgressCloudReference value in values)
            {
                if (value == null || value.ProfileKey != current.ProfileKey ||
                    (value.CandidateId == current.CandidateId && value.SnapshotId == current.SnapshotId) ||
                    !identities.Add(value.CandidateId + value.SnapshotId) || identities.Count > 32)
                {
                    throw new ArgumentException(
                        "History must be bounded, unique, same-profile and non-self.", parameter);
                }
                captured.Add(value);
            }
            return captured.AsReadOnly();
        }
    }
}
