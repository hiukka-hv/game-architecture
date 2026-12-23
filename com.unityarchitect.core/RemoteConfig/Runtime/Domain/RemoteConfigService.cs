using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Core.Async;
using UnityArchitect.Systems.Save;

[assembly: InternalsVisibleTo("UnityArchitect.RemoteConfig.Tests")]

namespace UnityArchitect.Systems.RemoteConfig
{
    internal sealed partial class RemoteConfigService :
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
        private string _lastError;
        private string _baseSnapshotError;
        private RemoteConfigSnapshot _cachedSnapshot;
        private string _cacheError;
        private bool _cacheLoaded;
        private int _disposed;

        public RemoteConfigSnapshot Current =>
            Volatile.Read(ref _current);

        public RemoteConfigSnapshot BaseSnapshot =>
            Volatile.Read(ref _baseSnapshot);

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
                new Dictionary<string, RemoteConfigValue>(StringComparer.Ordinal),
                nameof(defaults));
            _cacheKey = cacheKey;
            _isCacheEnabled = isCacheEnabled;
            _source = source;
            _snapshotApplier = snapshotApplier;
            _current = new RemoteConfigSnapshot(_defaults, RemoteConfigOrigin.Defaults, DateTimeOffset.MinValue);
            _baseSnapshot = _current;
            _lastNotifiedSnapshot = _current;
        }

        public async Task<RemoteConfigSnapshot> RefreshAsync(CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            using (CancellationTokenSource operationSource =
                CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _shutdownSource.Token))
            {
                CancellationToken operationToken = operationSource.Token;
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

                    RemoteConfigSnapshot fallback = GetFallbackSnapshot();
                    if (_source == null)
                    {
                        return await CommitSnapshotAsync(fallback, _cacheError, operationToken, false)
                            .ConfigureAwait(false);
                    }

                    (RemoteConfigSnapshot snapshot, string schemaIssue) =
                        await FetchSnapshotAsync(fallback, operationToken);
                    (bool cachePersisted, string cacheError) = await PersistCacheAsync(snapshot, operationToken);
                    string error = schemaIssue == null || cacheError == null
                        ? schemaIssue ?? cacheError
                        : schemaIssue + " " + cacheError;
                    return await CommitSnapshotAsync(snapshot, error, operationToken, cachePersisted)
                        .ConfigureAwait(false);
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

        // On a provider failure the fallback is committed (with the error) before the failure is rethrown.
        private async Task<(RemoteConfigSnapshot Snapshot, string SchemaIssue)> FetchSnapshotAsync(
            RemoteConfigSnapshot fallback,
            CancellationToken operationToken)
        {
            try
            {
                RemoteConfigPayload payload = await _source.FetchAsync(operationToken);
                operationToken.ThrowIfCancellationRequested();

                if (payload == null)
                {
                    throw new InvalidOperationException("Remote Config provider returned no payload.");
                }

                RemoteConfigSnapshot snapshot = CreateSchemaSnapshot(
                    payload.Values,
                    RemoteConfigOrigin.Remote,
                    payload.FetchedAtUtc,
                    payload.Issues,
                    out string schemaIssue);
                return (snapshot, schemaIssue);
            }
            catch (OperationCanceledException) when (operationToken.IsCancellationRequested)
            {
                await TryCommitCachedFallbackAsync(fallback, operationToken).ConfigureAwait(false);
                throw;
            }
            catch (Exception exception)
            {
                await CommitSnapshotAsync(fallback, exception.Message, operationToken, false)
                    .ConfigureAwait(false);
                throw new InvalidOperationException("Remote Config provider failed to fetch values.", exception);
            }
        }

        // A cancelled fetch (for example a startup timeout) must not discard a valid cache: commit it when the service
        // still runs on defaults. A failure here never replaces the cancellation; CommitSnapshotAsync records it.
        private async Task TryCommitCachedFallbackAsync(RemoteConfigSnapshot fallback, CancellationToken operationToken)
        {
            if (ReferenceEquals(fallback, BaseSnapshot) || Volatile.Read(ref _disposed) != 0)
            {
                return;
            }

            try
            {
                await CommitSnapshotAsync(
                        fallback,
                        "Remote Config fetch was canceled; cached values are in use.",
                        operationToken,
                        true)
                    .ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Disposal won the race, or outputs failed and LastError already says so.
            }
        }

        // A cache failure never fails the refresh; it is reported through the snapshot error instead.
        private async Task<(bool Persisted, string Error)> PersistCacheAsync(
            RemoteConfigSnapshot snapshot,
            CancellationToken operationToken)
        {
            if (!_isCacheEnabled)
            {
                return (false, null);
            }

            try
            {
                await _saveService.SaveAsync(_cacheKey, RemoteConfigCacheData.FromSnapshot(snapshot), operationToken);
                return (true, null);
            }
            catch (OperationCanceledException) when (operationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                operationToken.ThrowIfCancellationRequested();
                return (false, "Remote Config values were fetched but the cache could not be updated: " +
                    exception.Message);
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
                    throw new InvalidOperationException(applyError, exception);
                }
            }

            if (valuesChanged)
            {
                // A committed snapshot may still be awaiting successful output application.
                _lastNotifiedSnapshot = snapshot;
                SafeEventInvoker.InvokeSafely(Changed, snapshot);
            }
            return snapshot;
        }

        private RemoteConfigSnapshot CreateSchemaSnapshot(
            IReadOnlyDictionary<string, RemoteConfigValue> values,
            RemoteConfigOrigin origin,
            DateTimeOffset updatedAtUtc,
            IReadOnlyList<string> providerIssues,
            out string schemaIssue)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values));
            }

            var reconciled = new Dictionary<string, RemoteConfigValue>(_defaults, StringComparer.Ordinal);
            var ignored = new List<string>(providerIssues);

            foreach (KeyValuePair<string, RemoteConfigValue> pair in values)
            {
                if (!_defaults.TryGetValue(pair.Key, out RemoteConfigValue defaultValue))
                {
                    if (origin == RemoteConfigOrigin.Cache)
                    {
                        ignored.Add($"unknown key '{pair.Key}'");
                    }

                    continue;
                }

                if (pair.Value.Type != defaultValue.Type)
                {
                    ignored.Add($"key '{pair.Key}' is {pair.Value.Type}, expected {defaultValue.Type}");
                    continue;
                }

                reconciled[pair.Key] = pair.Value;
            }

            string holder = origin == RemoteConfigOrigin.Cache ? "cache" : "provider values";
            schemaIssue = ignored.Count == 0
                ? null
                : $"Remote Config {holder} ignored {string.Join(", ", ignored)}.";

            return new RemoteConfigSnapshot(reconciled, origin, updatedAtUtc);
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
                throw new ObjectDisposedException(nameof(RemoteConfigService));
            }
        }
    }
}
