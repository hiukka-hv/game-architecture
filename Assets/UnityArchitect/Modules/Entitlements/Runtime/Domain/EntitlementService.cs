using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Entitlements
{
    internal sealed class EntitlementService :
        IEntitlementService,
        IDisposable
    {
        private readonly object _sync = new object();
        private readonly IEntitlementProvider _provider;
        private readonly IReadOnlyList<EntitlementDefinition> _definitions;
        private readonly Dictionary<string, EntitlementDefinition>
            _definitionsById;
        private readonly IEntitlementClock _clock;
        private readonly CancellationTokenSource _lifetime =
            new CancellationTokenSource();

        private IReadOnlyList<EntitlementRecord> _records =
            Array.Empty<EntitlementRecord>();
        private Dictionary<string, EntitlementRecord> _recordsById =
            new Dictionary<string, EntitlementRecord>(StringComparer.Ordinal);
        private EntitlementServiceSnapshot _current;
        private Task _initializationTask;
        private Task _refreshTask;
        private bool _hasProviderSnapshot;
        private bool _disposed;

        public event Action<EntitlementServiceSnapshot> Changed;

        public EntitlementServiceSnapshot Current
        {
            get
            {
                lock (_sync)
                {
                    return _current;
                }
            }
        }

        public EntitlementService(
            IEntitlementProvider provider,
            IReadOnlyList<EntitlementDefinition> definitions)
            : this(provider, definitions, new SystemEntitlementClock())
        {
        }

        internal EntitlementService(
            IEntitlementProvider provider,
            IReadOnlyList<EntitlementDefinition> definitions,
            IEntitlementClock clock)
        {
            _provider = provider
                ?? throw new ArgumentNullException(nameof(provider));
            _clock = clock
                ?? throw new ArgumentNullException(nameof(clock));
            _definitions = CopyDefinitions(
                definitions,
                out _definitionsById);
            _current = new EntitlementServiceSnapshot(
                EntitlementServiceState.Uninitialized,
                _records);
            _provider.Changed += HandleProviderChanged;
        }

        public async Task InitializeAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();

            Task operation;
            TaskCompletionSource<bool> owner = null;
            EntitlementServiceSnapshot snapshot = null;

            lock (_sync)
            {
                if (_current.State == EntitlementServiceState.Ready ||
                    _current.State == EntitlementServiceState.Degraded)
                {
                    return;
                }

                if (_initializationTask == null)
                {
                    owner = CreateCompletionSource();
                    _initializationTask = owner.Task;
                    snapshot = SetStateLocked(
                        EntitlementServiceState.Initializing,
                        string.Empty);
                }

                operation = _initializationTask;
            }

            if (owner != null)
            {
                NotifyChanged(snapshot);
                _ = RunInitializationAsync(owner);
                _ = ObserveFailureAsync(operation);
            }

            await WaitForCallerAsync(operation, cancellationToken)
                .ConfigureAwait(false);
        }

        public async Task RefreshAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            await InitializeAsync(cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            Task operation;
            TaskCompletionSource<bool> owner = null;

            lock (_sync)
            {
                if (_refreshTask == null)
                {
                    owner = CreateCompletionSource();
                    _refreshTask = owner.Task;
                }

                operation = _refreshTask;
            }

            if (owner != null)
            {
                _ = RunRefreshAsync(owner);
                _ = ObserveFailureAsync(operation);
            }

            await WaitForCallerAsync(operation, cancellationToken)
                .ConfigureAwait(false);
        }

        public bool HasAccess(string entitlementId)
        {
            ThrowIfDisposed();
            string normalized = EntitlementId.Require(entitlementId);
            DateTimeOffset utcNow = _clock.UtcNow;

            lock (_sync)
            {
                if (!_definitionsById.ContainsKey(normalized))
                {
                    throw new ArgumentException(
                        $"Entitlement '{normalized}' is not in the catalog.",
                        nameof(entitlementId));
                }

                return _recordsById.TryGetValue(
                           normalized,
                           out EntitlementRecord record) &&
                       record.IsActiveAt(utcNow);
            }
        }

        public void Dispose()
        {
            EntitlementServiceSnapshot snapshot;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                snapshot = SetStateLocked(
                    EntitlementServiceState.Disposed,
                    string.Empty);
            }

            _provider.Changed -= HandleProviderChanged;
            _lifetime.Cancel();
            _lifetime.Dispose();
            InvokeSafely(Changed, snapshot);
        }

        private async Task RunInitializationAsync(
            TaskCompletionSource<bool> owner)
        {
            try
            {
                await _provider.InitializeAsync(
                        _definitions,
                        _lifetime.Token)
                    .ConfigureAwait(false);

                EntitlementServiceSnapshot snapshot =
                    ApplyProviderSnapshot(RequireProviderSnapshot());

                lock (_sync)
                {
                    _initializationTask = null;
                }

                owner.TrySetResult(true);
                NotifyChanged(snapshot);
            }
            catch (OperationCanceledException)
            {
                EntitlementServiceSnapshot snapshot;

                lock (_sync)
                {
                    _initializationTask = null;
                    snapshot = _disposed
                        ? _current
                        : SetFailureLocked(
                            "Entitlement initialization was cancelled.");
                }

                owner.TrySetCanceled();
                NotifyChanged(snapshot);
            }
            catch (Exception exception)
            {
                EntitlementServiceSnapshot snapshot;

                lock (_sync)
                {
                    _initializationTask = null;
                    snapshot = _disposed
                        ? _current
                        : SetFailureLocked(exception.Message);
                }

                owner.TrySetException(exception);
                NotifyChanged(snapshot);
            }
        }

        private async Task RunRefreshAsync(
            TaskCompletionSource<bool> owner)
        {
            try
            {
                await _provider.RefreshAsync(_lifetime.Token)
                    .ConfigureAwait(false);

                EntitlementServiceSnapshot snapshot =
                    ApplyProviderSnapshot(RequireProviderSnapshot());

                lock (_sync)
                {
                    _refreshTask = null;
                }

                owner.TrySetResult(true);
                NotifyChanged(snapshot);
            }
            catch (OperationCanceledException)
            {
                CompleteRefreshFailure(
                    owner,
                    "Entitlement refresh was cancelled.",
                    cancelled: true);
            }
            catch (Exception exception)
            {
                CompleteRefreshFailure(
                    owner,
                    exception.Message,
                    cancelled: false,
                    exception);
            }
        }

        private void CompleteRefreshFailure(
            TaskCompletionSource<bool> owner,
            string message,
            bool cancelled,
            Exception exception = null)
        {
            EntitlementServiceSnapshot snapshot;

            lock (_sync)
            {
                _refreshTask = null;
                snapshot = _disposed
                    ? _current
                    : SetFailureLocked(message);
            }

            if (cancelled)
            {
                owner.TrySetCanceled();
            }
            else
            {
                owner.TrySetException(exception);
            }

            NotifyChanged(snapshot);
        }

        private EntitlementProviderSnapshot RequireProviderSnapshot()
        {
            return _provider.Current
                ?? throw new InvalidOperationException(
                    "Entitlement provider returned no snapshot.");
        }

        private void HandleProviderChanged(
            EntitlementProviderSnapshot providerSnapshot)
        {
            if (providerSnapshot == null)
            {
                return;
            }

            if (!providerSnapshot.IsInitialized)
            {
                EntitlementServiceSnapshot unavailableSnapshot;

                lock (_sync)
                {
                    if (_disposed ||
                        _current.State ==
                            EntitlementServiceState.Uninitialized ||
                        _current.State ==
                            EntitlementServiceState.Initializing)
                    {
                        return;
                    }

                    unavailableSnapshot = SetFailureLocked(
                        string.IsNullOrWhiteSpace(providerSnapshot.LastError)
                            ? "Entitlement provider is not initialized."
                            : providerSnapshot.LastError);
                }

                NotifyChanged(unavailableSnapshot);
                return;
            }

            try
            {
                NotifyChanged(ApplyProviderSnapshot(providerSnapshot));
            }
            catch (Exception exception)
            {
                EntitlementServiceSnapshot snapshot;

                lock (_sync)
                {
                    if (_disposed)
                    {
                        return;
                    }

                    snapshot = SetFailureLocked(exception.Message);
                }

                NotifyChanged(snapshot);
            }
        }

        private EntitlementServiceSnapshot ApplyProviderSnapshot(
            EntitlementProviderSnapshot providerSnapshot)
        {
            if (!providerSnapshot.IsInitialized)
            {
                throw new InvalidOperationException(
                    "Entitlement provider snapshot is not initialized.");
            }

            lock (_sync)
            {
                if (_disposed)
                {
                    return _current;
                }

                Dictionary<string, EntitlementRecord> supplied =
                    IndexProviderRecords(providerSnapshot.Records);
                var ordered = new EntitlementRecord[_definitions.Count];
                var indexed = new Dictionary<string, EntitlementRecord>(
                    StringComparer.Ordinal);
                bool degraded = providerSnapshot.IsDegraded;

                for (int index = 0; index < _definitions.Count; index++)
                {
                    string id = _definitions[index].Id;

                    if (!supplied.TryGetValue(
                            id,
                            out EntitlementRecord record))
                    {
                        throw new InvalidOperationException(
                            $"Entitlement provider omitted catalog id '{id}'.");
                    }

                    if (record.State == EntitlementAccessState.Unknown)
                    {
                        degraded = true;

                        if (_recordsById.TryGetValue(
                                id,
                                out EntitlementRecord previous) &&
                            previous.State != EntitlementAccessState.Unknown)
                        {
                            record = previous;
                        }
                    }

                    ordered[index] = record;
                    indexed.Add(id, record);
                }

                _records = Array.AsReadOnly(ordered);
                _recordsById = indexed;
                _hasProviderSnapshot = true;

                return SetStateLocked(
                    degraded
                        ? EntitlementServiceState.Degraded
                        : EntitlementServiceState.Ready,
                    providerSnapshot.LastError);
            }
        }

        private Dictionary<string, EntitlementRecord> IndexProviderRecords(
            IReadOnlyList<EntitlementRecord> records)
        {
            if (records == null)
            {
                throw new InvalidOperationException(
                    "Entitlement provider records are missing.");
            }

            var indexed = new Dictionary<string, EntitlementRecord>(
                StringComparer.Ordinal);

            for (int index = 0; index < records.Count; index++)
            {
                EntitlementRecord record = records[index]
                    ?? throw new InvalidOperationException(
                        $"Entitlement provider record at index {index} is null.");

                if (!_definitionsById.ContainsKey(record.Id))
                {
                    throw new InvalidOperationException(
                        $"Entitlement provider returned unknown id '{record.Id}'.");
                }

                if (!indexed.TryAdd(record.Id, record))
                {
                    throw new InvalidOperationException(
                        $"Entitlement provider returned duplicate id '{record.Id}'.");
                }
            }

            return indexed;
        }

        private EntitlementServiceSnapshot SetFailureLocked(string message)
        {
            return SetStateLocked(
                _hasProviderSnapshot
                    ? EntitlementServiceState.Degraded
                    : EntitlementServiceState.Failed,
                string.IsNullOrWhiteSpace(message)
                    ? "Entitlement provider failed."
                    : message);
        }

        private EntitlementServiceSnapshot SetStateLocked(
            EntitlementServiceState state,
            string error)
        {
            _current = new EntitlementServiceSnapshot(
                state,
                _records,
                error);
            return _current;
        }

        private void ThrowIfDisposed()
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    throw new ObjectDisposedException(
                        nameof(EntitlementService));
                }
            }
        }

        private void NotifyChanged(EntitlementServiceSnapshot snapshot)
        {
            if (snapshot.State != EntitlementServiceState.Disposed)
            {
                lock (_sync)
                {
                    if (_disposed)
                    {
                        return;
                    }
                }
            }

            InvokeSafely(Changed, snapshot);
        }

        private static void InvokeSafely<T>(Action<T> handlers, T value)
        {
            if (handlers == null)
            {
                return;
            }

            Delegate[] invocationList = handlers.GetInvocationList();

            for (int index = 0; index < invocationList.Length; index++)
            {
                try
                {
                    ((Action<T>)invocationList[index]).Invoke(value);
                }
                catch
                {
                    // Observers must not corrupt entitlement ownership.
                }
            }
        }

        private static IReadOnlyList<EntitlementDefinition> CopyDefinitions(
            IReadOnlyList<EntitlementDefinition> definitions,
            out Dictionary<string, EntitlementDefinition> byId)
        {
            if (definitions == null || definitions.Count == 0)
            {
                throw new ArgumentException(
                    "Entitlements requires at least one definition.",
                    nameof(definitions));
            }

            var copy = new EntitlementDefinition[definitions.Count];
            byId = new Dictionary<string, EntitlementDefinition>(
                StringComparer.Ordinal);

            for (int index = 0; index < definitions.Count; index++)
            {
                EntitlementDefinition definition = definitions[index]
                    ?? throw new ArgumentException(
                        $"Entitlement definition at index {index} is null.",
                        nameof(definitions));

                if (!byId.TryAdd(definition.Id, definition))
                {
                    throw new ArgumentException(
                        $"Duplicate entitlement id '{definition.Id}'.",
                        nameof(definitions));
                }

                copy[index] = definition;
            }

            return Array.AsReadOnly(copy);
        }

        private static TaskCompletionSource<bool> CreateCompletionSource()
        {
            return new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
        }

        private static async Task ObserveFailureAsync(Task task)
        {
            try
            {
                await task.ConfigureAwait(false);
            }
            catch
            {
                // A caller may stop waiting while provider work continues.
            }
        }

        private static async Task WaitForCallerAsync(
            Task task,
            CancellationToken cancellationToken)
        {
            if (!cancellationToken.CanBeCanceled || task.IsCompleted)
            {
                await task.ConfigureAwait(false);
                return;
            }

            var cancellation = CreateCompletionSource();

            using (cancellationToken.Register(
                       state =>
                           ((TaskCompletionSource<bool>)state)
                           .TrySetResult(true),
                       cancellation))
            {
                if (task != await Task.WhenAny(task, cancellation.Task)
                        .ConfigureAwait(false))
                {
                    throw new OperationCanceledException(cancellationToken);
                }
            }

            await task.ConfigureAwait(false);
        }
    }

    internal interface IEntitlementClock
    {
        DateTimeOffset UtcNow { get; }
    }

    internal sealed class SystemEntitlementClock : IEntitlementClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
    }
}
