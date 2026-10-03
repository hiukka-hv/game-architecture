namespace UnityArchitect.Systems.PlayerProgress
{
    /// <summary>Immutable durable state. This is not proof that runtime owners have applied the snapshot.</summary>
    public sealed class PlayerProgressCheckpoint
    {
        internal PlayerProgressCheckpoint(
            object sessionIdentity,
            long revision,
            long acknowledgedRevision,
            string cloudRevision,
            string cloudSnapshotId,
            PlayerProgressSnapshot snapshot)
        {
            SessionIdentity = sessionIdentity;
            Revision = revision;
            AcknowledgedRevision = acknowledgedRevision;
            CloudRevision = cloudRevision;
            CloudSnapshotId = cloudSnapshotId;
            Snapshot = snapshot;
        }

        public long Revision { get; }
        public long AcknowledgedRevision { get; }
        public string CloudRevision { get; }
        public string CloudSnapshotId { get; }
        public PlayerProgressSnapshot Snapshot { get; }
        public bool IsPending => Revision != AcknowledgedRevision;

        internal object SessionIdentity { get; }
    }
}
