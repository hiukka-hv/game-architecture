
namespace UnityArchitect.Systems.Save
{
    public sealed class VersionedSaveLoadResult<TValue>
    {
        public VersionedSaveLoadStatus Status { get; }
        public TValue Value { get; }
        public int StoredSchemaVersion { get; }
        public int TargetSchemaVersion { get; }
        public string Error { get; }
        public bool Success =>
            Status == VersionedSaveLoadStatus.Succeeded;

        public bool WasMigrated =>
            Success &&
            StoredSchemaVersion != TargetSchemaVersion;

        internal VersionedSaveLoadResult(
            VersionedSaveLoadStatus status,
            TValue value,
            int storedSchemaVersion,
            int targetSchemaVersion,
            string error)
        {
            Status = status;
            Value = value;
            StoredSchemaVersion = storedSchemaVersion;
            TargetSchemaVersion = targetSchemaVersion;
            Error = error;
        }
    }
}
