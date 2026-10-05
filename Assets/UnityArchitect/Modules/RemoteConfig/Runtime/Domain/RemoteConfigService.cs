using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Save;

[assembly: InternalsVisibleTo("UnityArchitect.RemoteConfig.Tests")]

namespace UnityArchitect.Systems.RemoteConfig
{
    internal sealed class RemoteConfigService :
        IRemoteConfigService,
        IRemoteConfigOverrides,
        IDisposable
    {
        private readonly ISaveService _saveService;
        private readonly IReadOnlyDictionary<string, RemoteConfigValue>
            _defaults;
        private readonly IRemoteConfigSource _source;
        private readonly IRemoteConfigSnapshotApplier _snapshotApplier;
        private readonly string _cacheKey;
        private readonly bool _isCacheEnabled;
        private readonly object _stateGate = new object();
        private readonly SemaphoreSlim _refreshGate =
            new SemaphoreSlim(1, 1);
        private readonly CancellationTokenSource _shutdownSource =
            new CancellationTokenSource();

        private RemoteConfigSnapshot _current;
        private RemoteConfigSnapshot _baseSnapshot;
        private RemoteConfigSnapshot _lastNotifiedSnapshot;
        private readonly Dictionary<string, RemoteConfigValue> _overrides =
            new Dictionary<string, RemoteConfigValue>(StringComparer.Ordinal);

        public RemoteConfigSnapshot BaseSnapshot => Volatile.Read(ref _baseSnapshot);

        public bool IsOverridden(string key)
        {
            lock (_stateGate)
            {
                return key != null && _overrides.ContainsKey(key);
            }
        }

        public Task SetOverrideAsync(string key, RemoteConfigValue value,
            CancellationToken cancellationToken = default)
        {
            if (key == null || !_defaults.TryGetValue(key, out RemoteConfigValue expected) ||
                expected.Type != value.Type)
            {
                throw new ArgumentException("Override must match a declared key and value type.", nameof(key));
            }
            value.Validate(key);
            return ChangeOverrideAsync(key, value, cancellationToken);
        }

        public Task ClearOverrideAsync(string key, CancellationToken cancellationToken = default)
        {
            if (key == null || !_defaults.ContainsKey(key))
            {
                throw new ArgumentException("Unknown Remote Config key.", nameof(key));
            }
            return ChangeOverrideAsync(key, null, cancellationToken);
        }

        private async Task ChangeOverrideAsync(string key, RemoteConfigValue? value,
            CancellationToken cancellationToken)
        {
            ThrowIfDisposed();
            using (CancellationTokenSource source = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken, _shutdownSource.Token))
            {
                await _refreshGate.WaitAsync(source.Token);
                try
                {
                    lock (_stateGate)
                    {
                        ThrowIfOperationDisposedLocked();
                        source.Token.ThrowIfCancellationRequested();
                        if (value.HasValue)
                        {
                            _overrides[key] = value.Value;
                        }
                        else
                        {
                            _overrides.Remove(key);
                        }
                    }
                    await CommitSnapshotAsync(BaseSnapshot, _baseSnapshotError, CancellationToken.None, true);
                }
                finally
                {
                    _refreshGate.Release();
                }
            }
        }
        private string _lastError;
        private string _baseSnapshotError;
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

        public event Action<RemoteConfigSnapshot> Changed;

        public RemoteConfigService(
            ISaveService saveService,
            IReadOnlyDictionary<string, RemoteConfigValue> defaults,
            string cacheKey,
            IRemoteConfigSource source = null,
            IRemoteConfigSnapshotApplier snapshotApplier = null,
            bool isCacheEnabled = true)
        {
            if (isCacheEnabled)
            {
                _saveService = saveService
                    ?? throw new ArgumentNullException(nameof(saveService));
                SaveKeyValidator.Validate(cacheKey);
            }

            _defaults = RemoteConfigValues.Normalize(
                defaults ??
                new Dictionary<string, RemoteConfigValue>(
                    StringComparer.Ordinal),
                nameof(defaults));
            _cacheKey = cacheKey;
            _isCacheEnabled = isCacheEnabled;
            _source = source;
            _snapshotApplier = snapshotApplier;
            _current = new RemoteConfigSnapshot(
                _defaults,
                RemoteConfigOrigin.Defaults,
                DateTimeOffset.MinValue);
            _baseSnapshot = _current;
            _lastNotifiedSnapshot = _current;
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
                        return await CommitSnapshotAsync(
                            fallback,
                            _cacheError,
                            operationToken,
                            false).ConfigureAwait(false);
                    }

                    RemoteConfigPayload payload;
                    RemoteConfigSnapshot snapshot;

                    try
                    {
                        payload = await _source.FetchAsync(
                            operationToken);
                        operationToken.ThrowIfCancellationRequested();

                        if (payload == null)
                        {
                            throw new InvalidOperationException(
                                "Remote Config provider returned no payload.");
                        }

                        snapshot = CreateSchemaSnapshot(
                            payload.Values,
                            RemoteConfigOrigin.Remote,
                            payload.FetchedAtUtc,
                            true,
                            out _);
                    }
                    catch (OperationCanceledException)
                        when (operationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception exception)
                    {
                        await CommitSnapshotAsync(
                            fallback,
                            exception.Message,
                            operationToken,
                            false).ConfigureAwait(false);
                        throw new InvalidOperationException(
                            "Remote Config provider failed to fetch values.",
                            exception);
                    }

                    string cacheError = null;
                    bool cachePersisted = false;

                    if (_isCacheEnabled)
                    {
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
                    }

                    return await CommitSnapshotAsync(
                        snapshot,
                        cacheError,
                        operationToken,
                        cachePersisted).ConfigureAwait(false);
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
            if (!_isCacheEnabled)
            {
                return;
            }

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
                    RemoteConfigSnapshot rawSnapshot =
                        result.Value.ToSnapshot();
                    cachedSnapshot = CreateSchemaSnapshot(
                        rawSnapshot.Values,
                        RemoteConfigOrigin.Cache,
                        rawSnapshot.UpdatedAtUtc,
                        false,
                        out cacheError);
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
            RemoteConfigSnapshot current = BaseSnapshot;

            return current.Origin == RemoteConfigOrigin.Defaults &&
                   _cachedSnapshot != null
                ? _cachedSnapshot
                : current;
        }

        private async Task<RemoteConfigSnapshot> CommitSnapshotAsync(
            RemoteConfigSnapshot snapshot,
            string error,
            CancellationToken cancellationToken,
            bool persistenceCompleted)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            bool valuesChanged;

            lock (_stateGate)
            {
                ThrowIfOperationDisposedLocked();

                if (!persistenceCompleted)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                Volatile.Write(ref _baseSnapshot, snapshot);
                // Overrides retain source diagnostics without retaining a recovered output failure.
                _baseSnapshotError = error;
                if (_overrides.Count > 0)
                {
                    Dictionary<string, RemoteConfigValue> effective =
                        new Dictionary<string, RemoteConfigValue>(snapshot.Values, StringComparer.Ordinal);
                    foreach (KeyValuePair<string, RemoteConfigValue> pair in _overrides)
                    {
                        effective[pair.Key] = pair.Value;
                    }
                    snapshot = new RemoteConfigSnapshot(effective, snapshot.Origin, snapshot.UpdatedAtUtc);
                }
                valuesChanged = !_lastNotifiedSnapshot.HasSameValues(snapshot);
                Volatile.Write(ref _current, snapshot);
                Volatile.Write(ref _lastError, error);
            }

            if (_snapshotApplier != null)
            {
                try
                {
                    await _snapshotApplier
                        .ApplyAsync(snapshot, CancellationToken.None)
                        .ConfigureAwait(false);
                }
                catch (Exception exception)
                {
                    string applyError =
                        "Remote Config snapshot was committed but its " +
                        "runtime outputs could not be applied: " +
                        exception.Message;
                    Volatile.Write(ref _lastError, applyError);
                    throw new InvalidOperationException(
                        applyError,
                        exception);
                }
            }

            if (valuesChanged)
            {
                // A committed snapshot may still be awaiting successful output application.
                _lastNotifiedSnapshot = snapshot;
                Changed?.Invoke(snapshot);
            }
            return snapshot;
        }

        private RemoteConfigSnapshot CreateSchemaSnapshot(
            IReadOnlyDictionary<string, RemoteConfigValue> values,
            RemoteConfigOrigin origin,
            DateTimeOffset updatedAtUtc,
            bool rejectTypeMismatch,
            out string schemaIssue)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values));
            }

            var reconciled = new Dictionary<string, RemoteConfigValue>(
                _defaults,
                StringComparer.Ordinal);
            List<string> ignored = null;

            foreach (KeyValuePair<string, RemoteConfigValue> pair in values)
            {
                if (!_defaults.TryGetValue(
                        pair.Key,
                        out RemoteConfigValue defaultValue))
                {
                    (ignored ??= new List<string>()).Add(
                        $"unknown key '{pair.Key}'");
                    continue;
                }

                if (pair.Value.Type != defaultValue.Type)
                {
                    string mismatch =
                        $"key '{pair.Key}' is {pair.Value.Type}, expected " +
                        $"{defaultValue.Type}";
                    if (rejectTypeMismatch)
                    {
                        throw new InvalidOperationException(
                            "Remote Config provider returned an invalid " +
                            mismatch + ".");
                    }

                    (ignored ??= new List<string>()).Add(mismatch);
                    continue;
                }

                reconciled[pair.Key] = pair.Value;
            }

            schemaIssue = ignored == null
                ? null
                : "Remote Config cache ignored " +
                  string.Join(", ", ignored) + ".";

            return new RemoteConfigSnapshot(
                reconciled,
                origin,
                updatedAtUtc);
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
                    case RemoteConfigValueType.Json:
                        return RemoteConfigValue.FromJson(
                            stringValue);
                    default:
                        throw new InvalidOperationException(
                            $"Remote Config cache key '{key}' has " +
                            $"unsupported type '{type}'.");
                }
            }
        }
    }
}
