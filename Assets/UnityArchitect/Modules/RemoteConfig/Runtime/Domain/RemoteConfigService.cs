using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Systems.RemoteConfig
{
    internal sealed class RemoteConfigService :
        IRemoteConfigService,
        IDisposable
    {
        private readonly ISaveService _saveService;
        private readonly IRemoteConfigSource _source;
        private readonly string _cacheKey;
        private readonly SemaphoreSlim _refreshGate =
            new SemaphoreSlim(1, 1);

        private RemoteConfigSnapshot _current;
        private string _lastError;
        private bool _cacheLoaded;
        private int _disposed;

        public RemoteConfigSnapshot Current =>
            Volatile.Read(ref _current);

        public bool HasRemoteSource =>
            _source != null;

        public string LastError =>
            Volatile.Read(ref _lastError);

        public RemoteConfigService(
            ISaveService saveService,
            IReadOnlyDictionary<string, RemoteConfigValue> defaults,
            string cacheKey,
            IRemoteConfigSource source = null)
        {
            _saveService = saveService
                ?? throw new ArgumentNullException(nameof(saveService));
            SaveKeyValidator.Validate(cacheKey);

            _cacheKey = cacheKey;
            _source = source;
            _current = new RemoteConfigSnapshot(
                defaults ??
                new Dictionary<string, RemoteConfigValue>(
                    StringComparer.Ordinal),
                RemoteConfigOrigin.Defaults,
                DateTimeOffset.MinValue);
        }

        public async Task<RemoteConfigSnapshot> RefreshAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            await _refreshGate.WaitAsync(cancellationToken);

            try
            {
                ThrowIfDisposed();
                await LoadCacheOnceAsync(cancellationToken);

                if (_source == null)
                {
                    return Current;
                }

                RemoteConfigPayload payload;

                try
                {
                    payload = await _source.FetchAsync(
                        cancellationToken);
                    cancellationToken.ThrowIfCancellationRequested();
                }
                catch (OperationCanceledException)
                    when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    Volatile.Write(
                        ref _lastError,
                        exception.Message);
                    throw new InvalidOperationException(
                        "Remote Config provider failed to fetch values.",
                        exception);
                }

                if (payload == null)
                {
                    const string Error =
                        "Remote Config provider returned no payload.";
                    Volatile.Write(ref _lastError, Error);
                    throw new InvalidOperationException(Error);
                }

                RemoteConfigSnapshot snapshot =
                    new RemoteConfigSnapshot(
                        payload.Values,
                        RemoteConfigOrigin.Remote,
                        payload.FetchedAtUtc);
                string cacheError = null;

                try
                {
                    await _saveService.SaveAsync(
                        _cacheKey,
                        RemoteConfigCacheData.FromSnapshot(snapshot),
                        cancellationToken);
                }
                catch (OperationCanceledException)
                    when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    cacheError =
                        "Remote Config values were fetched but the cache " +
                        $"could not be updated: {exception.Message}";
                }

                cancellationToken.ThrowIfCancellationRequested();
                Volatile.Write(ref _current, snapshot);
                Volatile.Write(ref _lastError, cacheError);
                return snapshot;
            }
            finally
            {
                _refreshGate.Release();
            }
        }

        private async Task LoadCacheOnceAsync(
            CancellationToken cancellationToken)
        {
            if (_cacheLoaded)
            {
                return;
            }

            try
            {
                SaveLoadResult<RemoteConfigCacheData> result =
                    await _saveService.TryLoadAsync<
                        RemoteConfigCacheData>(
                        _cacheKey,
                        cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();

                if (result.Success)
                {
                    RemoteConfigSnapshot cached =
                        result.Value.ToSnapshot();
                    Volatile.Write(ref _current, cached);
                    Volatile.Write(ref _lastError, null);
                }
                else if (result.Status == SaveLoadStatus.Corrupted)
                {
                    Volatile.Write(
                        ref _lastError,
                        "Remote Config cache is corrupted: " +
                        result.Error);
                }

                _cacheLoaded = true;
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                Volatile.Write(
                    ref _lastError,
                    "Remote Config cache could not be loaded: " +
                    exception.Message);
                _cacheLoaded = true;
            }
        }

        public void Dispose()
        {
            Interlocked.Exchange(ref _disposed, 1);
        }

        private void ThrowIfDisposed()
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                throw new ObjectDisposedException(
                    nameof(RemoteConfigService));
            }
        }

        [Serializable]
        private sealed class RemoteConfigCacheData
        {
            public string updatedAtUtc;
            public RemoteConfigCacheEntry[] entries =
                Array.Empty<RemoteConfigCacheEntry>();

            public static RemoteConfigCacheData FromSnapshot(
                RemoteConfigSnapshot snapshot)
            {
                RemoteConfigCacheEntry[] serialized =
                    new RemoteConfigCacheEntry[
                        snapshot.Values.Count];
                int index = 0;

                foreach (KeyValuePair<
                         string,
                         RemoteConfigValue> pair
                         in snapshot.Values)
                {
                    serialized[index++] =
                        RemoteConfigCacheEntry.FromValue(
                            pair.Key,
                            pair.Value);
                }

                Array.Sort(
                    serialized,
                    (left, right) => string.Compare(
                        left.key,
                        right.key,
                        StringComparison.Ordinal));

                return new RemoteConfigCacheData
                {
                    updatedAtUtc =
                        snapshot.UpdatedAtUtc.ToString(
                            "O",
                            CultureInfo.InvariantCulture),
                    entries = serialized
                };
            }

            public RemoteConfigSnapshot ToSnapshot()
            {
                if (!DateTimeOffset.TryParse(
                        updatedAtUtc,
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.RoundtripKind,
                        out DateTimeOffset updatedAt))
                {
                    throw new InvalidOperationException(
                        "Remote Config cache has an invalid timestamp.");
                }

                RemoteConfigCacheEntry[] source =
                    entries ??
                    Array.Empty<RemoteConfigCacheEntry>();
                Dictionary<string, RemoteConfigValue> values =
                    new Dictionary<string, RemoteConfigValue>(
                        source.Length,
                        StringComparer.Ordinal);

                for (int index = 0; index < source.Length; index++)
                {
                    RemoteConfigCacheEntry entry =
                        source[index]
                        ?? throw new InvalidOperationException(
                            $"Remote Config cache entry {index} is null.");
                    values.Add(
                        entry.key,
                        entry.ToValue());
                }

                return new RemoteConfigSnapshot(
                    values,
                    RemoteConfigOrigin.Cache,
                    updatedAt);
            }
        }

        [Serializable]
        private sealed class RemoteConfigCacheEntry
        {
            public string key;
            public RemoteConfigValueType type;
            public string stringValue;
            public bool booleanValue;
            public long integerValue;
            public double numberValue;

            public static RemoteConfigCacheEntry FromValue(
                string key,
                RemoteConfigValue value)
            {
                return new RemoteConfigCacheEntry
                {
                    key = key,
                    type = value.Type,
                    stringValue = value.StringValue,
                    booleanValue = value.BooleanValue,
                    integerValue = value.IntegerValue,
                    numberValue = value.NumberValue
                };
            }

            public RemoteConfigValue ToValue()
            {
                switch (type)
                {
                    case RemoteConfigValueType.String:
                        return RemoteConfigValue.FromString(
                            stringValue);
                    case RemoteConfigValueType.Boolean:
                        return RemoteConfigValue.FromBoolean(
                            booleanValue);
                    case RemoteConfigValueType.Integer:
                        return RemoteConfigValue.FromInteger(
                            integerValue);
                    case RemoteConfigValueType.Number:
                        return RemoteConfigValue.FromNumber(
                            numberValue);
                    default:
                        throw new InvalidOperationException(
                            $"Remote Config cache key '{key}' has " +
                            $"unsupported type '{type}'.");
                }
            }
        }
    }
}
