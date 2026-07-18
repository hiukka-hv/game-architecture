using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Save
{
    internal sealed class SaveService : ISaveService
    {
        private readonly ISaveStorage _storage;
        private readonly ISaveSerializer _serializer;

        public SaveService(
            ISaveStorage storage,
            ISaveSerializer serializer)
        {
            _storage = storage
                ?? throw new ArgumentNullException(nameof(storage));

            _serializer = serializer
                ?? throw new ArgumentNullException(nameof(serializer));
        }

        public async Task SaveAsync<TValue>(
            string key,
            TValue value,
            CancellationToken cancellationToken = default)
        {
            ValidateKey(key);

            if (ReferenceEquals(value, null))
            {
                throw new ArgumentNullException(nameof(value));
            }

            cancellationToken.ThrowIfCancellationRequested();

            byte[] data =
                _serializer.Serialize(value);

            if (data == null)
            {
                throw new InvalidOperationException(
                    $"Serializer returned null while saving '{key}'.");
            }

            if (data.Length == 0)
            {
                throw new InvalidOperationException(
                    $"Serializer returned empty data while saving '{key}'.");
            }

            await _storage.WriteAsync(
                key,
                data,
                cancellationToken);
        }

        public async Task<TValue> LoadAsync<TValue>(
            string key,
            CancellationToken cancellationToken = default)
        {
            ValidateKey(key);

            byte[] data =
                await _storage.ReadAsync(
                    key,
                    cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();

            return Deserialize<TValue>(
                key,
                data);
        }

        public async Task<SaveLoadResult<TValue>> TryLoadAsync<TValue>(
            string key,
            CancellationToken cancellationToken = default)
        {
            ValidateKey(key);

            byte[] data =
                await _storage.TryReadAsync(
                    key,
                    cancellationToken);

            if (data == null)
            {
                return SaveLoadResult<TValue>.NotFound();
            }

            cancellationToken.ThrowIfCancellationRequested();

            TValue value;

            try
            {
                value =
                    Deserialize<TValue>(
                        key,
                        data);
            }
            catch (InvalidOperationException)
            {
                return SaveLoadResult<TValue>.Corrupted();
            }
            catch (ArgumentException)
            {
                return SaveLoadResult<TValue>.Corrupted();
            }

            return SaveLoadResult<TValue>.Succeeded(
                value);
        }

        public Task<bool> ExistsAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            ValidateKey(key);

            return _storage.ExistsAsync(
                key,
                cancellationToken);
        }

        public Task DeleteAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            ValidateKey(key);

            return _storage.DeleteAsync(
                key,
                cancellationToken);
        }

        public Task DeleteAllAsync(
            CancellationToken cancellationToken = default)
        {
            return _storage.DeleteAllAsync(
                cancellationToken);
        }

        private TValue Deserialize<TValue>(
            string key,
            byte[] data)
        {
            if (data == null)
            {
                throw new InvalidOperationException(
                    $"Save storage returned null data for '{key}'.");
            }

            if (data.Length == 0)
            {
                throw new InvalidOperationException(
                    $"Save '{key}' contains no data.");
            }

            TValue value =
                _serializer.Deserialize<TValue>(
                    data);

            if (ReferenceEquals(value, null))
            {
                throw new InvalidOperationException(
                    $"Serializer returned null while loading '{key}'.");
            }

            return value;
        }

        private static void ValidateKey(
            string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException(
                    "Save key cannot be null or whitespace.",
                    nameof(key));
            }
        }
    }
}
