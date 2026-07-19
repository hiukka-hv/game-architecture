using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Save
{
    internal sealed class VersionedSaveService : IVersionedSaveService
    {
        private const int CurrentEnvelopeFormat = 1;

        private readonly ISaveStorage _storage;
        private readonly ISaveSerializer _serializer;
        private readonly SaveMigrationRegistry _migrations;

        public VersionedSaveService(
            ISaveStorage storage,
            ISaveSerializer serializer,
            SaveMigrationRegistry migrations)
        {
            _storage = storage
                ?? throw new ArgumentNullException(nameof(storage));
            _serializer = serializer
                ?? throw new ArgumentNullException(nameof(serializer));
            _migrations = migrations
                ?? throw new ArgumentNullException(nameof(migrations));
        }

        public async Task SaveAsync<TValue>(
            string key,
            TValue value,
            int schemaVersion,
            CancellationToken cancellationToken = default)
        {
            ValidateKeyAndVersion(key, schemaVersion);

            if (ReferenceEquals(value, null))
            {
                throw new ArgumentNullException(nameof(value));
            }

            byte[] payload = _serializer.Serialize(value);
            SaveEnvelope envelope = new SaveEnvelope
            {
                FormatVersion = CurrentEnvelopeFormat,
                SchemaVersion = schemaVersion,
                Payload = Convert.ToBase64String(payload)
            };

            await _storage.WriteAsync(
                key,
                _serializer.Serialize(envelope),
                cancellationToken);
        }

        public async Task<VersionedSaveLoadResult<TValue>> TryLoadAsync<TValue>(
            string key,
            int targetSchemaVersion,
            CancellationToken cancellationToken = default)
        {
            ValidateKeyAndVersion(key, targetSchemaVersion);

            byte[] storedData =
                await _storage.TryReadAsync(key, cancellationToken);

            if (storedData == null)
            {
                return Result<TValue>(
                    VersionedSaveLoadStatus.NotFound,
                    default,
                    0,
                    targetSchemaVersion);
            }

            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                int storedSchemaVersion;
                byte[] payload = Unpack(
                    storedData,
                    out storedSchemaVersion);

                if (storedSchemaVersion > targetSchemaVersion)
                {
                    return Result<TValue>(
                        VersionedSaveLoadStatus.NewerSchema,
                        default,
                        storedSchemaVersion,
                        targetSchemaVersion);
                }

                TValue value = _serializer.Deserialize<TValue>(payload);

                if (storedSchemaVersion < targetSchemaVersion)
                {
                    try
                    {
                        value = _migrations.Migrate(
                            value,
                            storedSchemaVersion,
                            targetSchemaVersion);
                    }
                    catch (SaveMigrationMissingException)
                    {
                        return Result<TValue>(
                            VersionedSaveLoadStatus.MigrationMissing,
                            default,
                            storedSchemaVersion,
                            targetSchemaVersion);
                    }
                }

                return Result(
                    VersionedSaveLoadStatus.Succeeded,
                    value,
                    storedSchemaVersion,
                    targetSchemaVersion);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (InvalidOperationException)
            {
                return Result<TValue>(
                    VersionedSaveLoadStatus.Corrupted,
                    default,
                    0,
                    targetSchemaVersion);
            }
            catch (ArgumentException)
            {
                return Result<TValue>(
                    VersionedSaveLoadStatus.Corrupted,
                    default,
                    0,
                    targetSchemaVersion);
            }
            catch (FormatException)
            {
                return Result<TValue>(
                    VersionedSaveLoadStatus.Corrupted,
                    default,
                    0,
                    targetSchemaVersion);
            }
        }

        private byte[] Unpack(
            byte[] storedData,
            out int schemaVersion)
        {
            SaveEnvelope envelope =
                _serializer.Deserialize<SaveEnvelope>(storedData);

            if (envelope.FormatVersion == 0 &&
                string.IsNullOrEmpty(envelope.Payload))
            {
                schemaVersion = 0;
                return storedData;
            }

            if (envelope.FormatVersion != CurrentEnvelopeFormat ||
                envelope.SchemaVersion < 0 ||
                string.IsNullOrWhiteSpace(envelope.Payload))
            {
                throw new InvalidOperationException(
                    "Save envelope is invalid or unsupported.");
            }

            schemaVersion = envelope.SchemaVersion;
            return Convert.FromBase64String(envelope.Payload);
        }

        private static VersionedSaveLoadResult<TValue> Result<TValue>(
            VersionedSaveLoadStatus status,
            TValue value,
            int storedSchemaVersion,
            int targetSchemaVersion)
        {
            return new VersionedSaveLoadResult<TValue>(
                status,
                value,
                storedSchemaVersion,
                targetSchemaVersion);
        }

        private static void ValidateKeyAndVersion(
            string key,
            int schemaVersion)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException(
                    "Save key cannot be empty.",
                    nameof(key));
            }

            if (schemaVersion < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(schemaVersion));
            }
        }

        [Serializable]
        private sealed class SaveEnvelope
        {
            public int FormatVersion;
            public int SchemaVersion;
            public string Payload;
        }
    }
}
