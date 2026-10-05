using System;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Save
{
    internal sealed class VersionedSaveService : IVersionedSaveService
    {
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
            cancellationToken.ThrowIfCancellationRequested();

            if (ReferenceEquals(value, null))
            {
                throw new ArgumentNullException(nameof(value));
            }

            byte[] payload = _serializer.Serialize(value);
            ValidateSerializedData(payload, key, "payload");
            cancellationToken.ThrowIfCancellationRequested();

            SaveEnvelope envelope = new SaveEnvelope
            {
                FormatVersion = SaveEnvelopeFormat.Current,
                SchemaVersion = schemaVersion,
                Payload = Convert.ToBase64String(payload),
                PayloadChecksum = ComputeChecksum(payload)
            };

            byte[] envelopeData = _serializer.Serialize(envelope);
            ValidateSerializedData(envelopeData, key, "envelope");

            await _storage.WriteAsync(
                key,
                envelopeData,
                cancellationToken);
        }

        public async Task<VersionedSaveLoadResult<TValue>> TryLoadAsync<TValue>(
            string key,
            int targetSchemaVersion,
            CancellationToken cancellationToken = default)
        {
            ValidateKeyAndVersion(key, targetSchemaVersion);
            cancellationToken.ThrowIfCancellationRequested();

            byte[] storedData =
                await _storage.TryReadAsync(key, cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();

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
                        targetSchemaVersion,
                        $"Stored schema {storedSchemaVersion} is newer than " +
                        $"supported schema {targetSchemaVersion}.");
                }

                TValue value = _serializer.Deserialize<TValue>(payload);

                if (ReferenceEquals(value, null))
                {
                    throw new InvalidOperationException(
                        $"Serializer returned null while loading '{key}'.");
                }

                if (storedSchemaVersion < targetSchemaVersion)
                {
                    try
                    {
                        value = _migrations.Migrate(
                            value,
                            storedSchemaVersion,
                            targetSchemaVersion);
                    }
                    catch (SaveMigrationMissingException exception)
                    {
                        return Result<TValue>(
                            VersionedSaveLoadStatus.MigrationMissing,
                            default,
                            storedSchemaVersion,
                            targetSchemaVersion,
                            exception.Message);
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
            catch (InvalidOperationException exception)
            {
                return Result<TValue>(
                    VersionedSaveLoadStatus.Corrupted,
                    default,
                    0,
                    targetSchemaVersion,
                    exception.Message);
            }
            catch (ArgumentException exception)
            {
                return Result<TValue>(
                    VersionedSaveLoadStatus.Corrupted,
                    default,
                    0,
                    targetSchemaVersion,
                    exception.Message);
            }
            catch (FormatException exception)
            {
                return Result<TValue>(
                    VersionedSaveLoadStatus.Corrupted,
                    default,
                    0,
                    targetSchemaVersion,
                    exception.Message);
            }
        }

        private byte[] Unpack(
            byte[] storedData,
            out int schemaVersion)
        {
            SaveEnvelope envelope =
                _serializer.Deserialize<SaveEnvelope>(storedData);

            if (envelope == null)
            {
                throw new InvalidOperationException(
                    "Serializer returned a null save envelope.");
            }

            if (envelope.FormatVersion == 0 &&
                string.IsNullOrEmpty(envelope.Payload))
            {
                schemaVersion = 0;
                return storedData;
            }

            bool isSupportedEnvelope =
                SaveEnvelopeFormat.IsSupported(
                    envelope.FormatVersion);

            if (!isSupportedEnvelope ||
                envelope.SchemaVersion < 0 ||
                string.IsNullOrWhiteSpace(envelope.Payload))
            {
                throw new InvalidOperationException(
                    "Save envelope is invalid or unsupported.");
            }

            schemaVersion = envelope.SchemaVersion;
            byte[] payload = Convert.FromBase64String(envelope.Payload);

            if (envelope.FormatVersion == SaveEnvelopeFormat.Current)
            {
                ValidateChecksum(
                    payload,
                    envelope.PayloadChecksum);
            }

            return payload;
        }

        private static string ComputeChecksum(
            byte[] payload)
        {
            using (SHA256 sha256 = SHA256.Create())
            {
                return Convert.ToBase64String(
                    sha256.ComputeHash(payload));
            }
        }

        private static void ValidateChecksum(
            byte[] payload,
            string expectedChecksum)
        {
            if (string.IsNullOrWhiteSpace(expectedChecksum))
            {
                throw new InvalidOperationException(
                    "Save envelope checksum is missing.");
            }

            string actualChecksum = ComputeChecksum(payload);

            if (!string.Equals(
                    actualChecksum,
                    expectedChecksum,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Save payload checksum does not match.");
            }
        }

        private static VersionedSaveLoadResult<TValue> Result<TValue>(
            VersionedSaveLoadStatus status,
            TValue value,
            int storedSchemaVersion,
            int targetSchemaVersion,
            string error = null)
        {
            return new VersionedSaveLoadResult<TValue>(
                status,
                value,
                storedSchemaVersion,
                targetSchemaVersion,
                error);
        }

        private static void ValidateKeyAndVersion(
            string key,
            int schemaVersion)
        {
            SaveKeyValidator.Validate(key);

            if (schemaVersion < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(schemaVersion));
            }
        }

        private static void ValidateSerializedData(
            byte[] data,
            string key,
            string contentName)
        {
            if (data == null || data.Length == 0)
            {
                throw new InvalidOperationException(
                    $"Serializer returned empty {contentName} while saving '{key}'.");
            }
        }

        [Serializable]
        private sealed class SaveEnvelope
        {
            public int FormatVersion;
            public int SchemaVersion;
            public string Payload;
            public string PayloadChecksum;
        }
    }
}
