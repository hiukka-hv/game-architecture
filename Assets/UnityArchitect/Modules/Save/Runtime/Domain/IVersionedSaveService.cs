using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Save
{
    public static class SaveEnvelopeFormat
    {
        public const int Legacy = 1;
        public const int Current = 2;

        public static bool IsSupported(int formatVersion)
        {
            return formatVersion == Legacy ||
                   formatVersion == Current;
        }
    }

    public enum VersionedSaveLoadStatus
    {
        Succeeded = 0,
        NotFound = 1,
        Corrupted = 2,
        NewerSchema = 3,
        MigrationMissing = 4
    }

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

    public interface IVersionedSaveService
    {
        Task SaveAsync<TValue>(
            string key,
            TValue value,
            int schemaVersion,
            CancellationToken cancellationToken = default);

        Task<VersionedSaveLoadResult<TValue>> TryLoadAsync<TValue>(
            string key,
            int targetSchemaVersion,
            CancellationToken cancellationToken = default);
    }

    public interface ISaveMigrationRegistry
    {
        void Register<TValue>(
            int fromSchemaVersion,
            int toSchemaVersion,
            Func<TValue, TValue> migration);
    }
}
