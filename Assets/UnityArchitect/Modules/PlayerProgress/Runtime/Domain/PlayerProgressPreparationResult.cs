namespace UnityArchitect.Systems.PlayerProgress
{
    /// <summary>A candidate only. Success does not commit storage, cloud state or runtime owners.</summary>
    public sealed class PlayerProgressPreparationResult
    {
        internal PlayerProgressPreparationResult(
            PlayerProgressPreparationStatus status,
            PlayerProgressSnapshot snapshot = null,
            bool wasMigrated = false,
            string sectionId = null,
            string error = null)
        {
            Status = status;
            Snapshot = snapshot;
            WasMigrated = wasMigrated;
            SectionId = sectionId;
            Error = error;
        }

        public PlayerProgressPreparationStatus Status { get; }
        public bool Success => Status == PlayerProgressPreparationStatus.Succeeded;
        public PlayerProgressSnapshot Snapshot { get; }
        public bool WasMigrated { get; }
        public string SectionId { get; }
        public string Error { get; }
    }
}
