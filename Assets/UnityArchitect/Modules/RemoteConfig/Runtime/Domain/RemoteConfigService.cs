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
        private readonly object _stateGate = new object();
        private readonly SemaphoreSlim _refreshGate =
            new SemaphoreSlim(1, 1);
        private readonly CancellationTokenSource _shutdownSource =
            new CancellationTokenSource();

        private RemoteConfigSnapshot _current;
        private string _lastError;
        private RemoteConfigSnapshot _cachedSnapshot;
        private string _cacheError;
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

            using (CancellationTokenSource operationSource =
                   CancellationTokenSource.CreateLinkedTokenSource(
                       cancellationToken,
                       _shutdownSource.Token))
            {
                CancellationToken operationToken =
                    operationSource.Token;
                bool entered = false;

                try
                {
                    await _refreshGate.WaitAsync(operationToken);
                    entered = true;

                    lock (_stateGate)
                    {
                        ThrowIfOperationDisposedLocked();
                    }

                    await LoadCacheOnceAsync(operationToken);

                    RemoteConfigSnapshot fallback =
                        GetFallbackSnapshot();

                    if (_source == null)
                    {
                        return CommitSnapshot(
                            fallback,
                            _cacheError,
                            operationToken,
                            false);
                    }

                    RemoteConfigPayload payload;

                    try
                    {
                        payload = await _source.FetchAsync(
                            operationToken);
                        operationToken.ThrowIfCancellationRequested();
                    }
                    catch (OperationCanceledException)
                        when (operationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception exception)
                    {
                        CommitSnapshot(
                            fallback,
                            exception.Message,
                            operationToken,
                            false);
                        throw new InvalidOperationException(
                            "Remote Config provider failed to fetch values.",
                            exception);
                    }

                    if (payload == null)
                    {
                        const string Error =
                            "Remote Config provider returned no payload.";
                        CommitSnapshot(
                            fallback,
                            Error,
                            operationToken,
                            false);
                        throw new InvalidOperationException(Error);
                    }

                    RemoteConfigSnapshot snapshot =
                        new RemoteConfigSnapshot(payload);
                    string cacheError = null;
                    bool cachePersisted = false;

                    try
                    {
                        await _saveService.SaveAsync(
                            _cacheKey,
                            RemoteConfigCacheData.FromSnapshot(snapshot),
                            operationToken);
                        cachePersisted = true;
                    }
                    catch (OperationCanceledException)
                        when (operationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception exception)
                    {
                        operationToken.ThrowIfCancellationRequested();
                        cacheError =
                            "Remote Config values were fetched but the " +
                            "cache could not be updated: " +
                            exception.Message;
                    }

                    return CommitSnapshot(
                        snapshot,
                        cacheError,
                        operationToken,
                        cachePersisted);
                }
                finally
                {
                    if (entered)
                    {
                        _refreshGate.Release();
                    }
                }
            }
        }

        private async Task LoadCacheOnceAsync(
            CancellationToken cancellationToken)
        {
            if (_cacheLoaded)
            {
                return;
            }

            RemoteConfigSnapshot cachedSnapshot = null;
            string cacheError = null;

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
                    cachedSnapshot = result.Value.ToSnapshot();
                }
                else if (result.Status == SaveLoadStatus.Corrupted)
                {
                    cacheError =
                        "Remote Config cache is corrupted: " +
                        result.Error;
                }
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                cacheError =
                    "Remote Config cache could not be loaded: " +
                    exception.Message;
            }

            lock (_stateGate)
            {
                ThrowIfOperationDisposedLocked();
                cancellationToken.ThrowIfCancellationRequested();
                _cachedSnapshot = cachedSnapshot;
                _cacheError = cacheError;
                _cacheLoaded = true;
            }
        }

        public void Dispose()
        {
            lock (_stateGate)
            {
                if (_disposed != 0)
                {
                    return;
                }

                Volatile.Write(ref _disposed, 1);
            }

            _shutdownSource.Cancel();
        }

        private RemoteConfigSnapshot GetFallbackSnapshot()
        {
            RemoteConfigSnapshot current = Current;

            return current.Origin == RemoteConfigOrigin.Defaults &&
                   _cachedSnapshot != null
                ? _cachedSnapshot
                : current;
        }

        private RemoteConfigSnapshot CommitSnapshot(
            RemoteConfigSnapshot snapshot,
            string error,
            CancellationToken cancellationToken,
            bool persistenceCompleted)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            lock (_stateGate)
            {
                ThrowIfOperationDisposedLocked();

                if (!persistenceCompleted)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                Volatile.Write(ref _current, snapshot);
                Volatile.Write(ref _lastError, error);
                return snapshot;
            }
        }

        private void ThrowIfOperationDisposedLocked()
        {
            if (_disposed != 0)
            {
                throw new OperationCanceledException(
                    "Remote Config refresh was canceled during shutdown.",
                    null,
                    _shutdownSource.Token);
            }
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
