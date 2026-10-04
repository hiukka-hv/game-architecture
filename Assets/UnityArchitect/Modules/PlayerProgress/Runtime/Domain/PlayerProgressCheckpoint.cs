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
            PlayerProgressSnapshot snapshot,
            PlayerProgressCloudReference cloudReference = null,
            PlayerProgressPendingUpload pendingUpload = null)
        {
            SessionIdentity = sessionIdentity;
            Revision = revision;
            AcknowledgedRevision = acknowledgedRevision;
            CloudRevision = cloudRevision;
            CloudSnapshotId = cloudSnapshotId;
            Snapshot = snapshot;
            CloudReference = cloudReference;
            PendingUpload = pendingUpload;
        }

        public long Revision { get; }
        public long AcknowledgedRevision { get; }
        public string CloudRevision { get; }
        public string CloudSnapshotId { get; }
        public PlayerProgressSnapshot Snapshot { get; }
        public PlayerProgressCloudReference CloudReference { get; }
        public PlayerProgressPendingUpload PendingUpload { get; }
        public bool IsCloudBaselineUnresolved => AcknowledgedRevision > 0 && CloudReference == null;
        public bool IsPending => Revision != AcknowledgedRevision;

        internal object SessionIdentity { get; }
    }
}
