using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Privacy
{
    internal sealed partial class PrivacyConsentService :
        IPrivacyConsentService,
        IPrivacyConsentDecisionService,
        IDisposable
    {
        private readonly object _sync = new object();
        private readonly IPrivacyConsentProvider _provider;
        private readonly IReadOnlyList<PrivacyConsentDefinition> _purposes;
        private readonly Dictionary<string, PrivacyConsentDefinition>
            _purposesById;
        private readonly CancellationTokenSource _lifetime =
            new CancellationTokenSource();
        private readonly SemaphoreSlim _providerGate =
            new SemaphoreSlim(1, 1);

        private IReadOnlyList<PrivacyConsentRecord> _records =
            Array.Empty<PrivacyConsentRecord>();
        private Dictionary<string, PrivacyConsentRecord> _recordsById =
            new Dictionary<string, PrivacyConsentRecord>(
                StringComparer.Ordinal);
        private PrivacyConsentServiceSnapshot _current;
        private Task _initializationTask;
        private Task _refreshTask;
        private Task _interactiveTask;
        private PrivacyInteractiveOperation? _interactiveOperation;
        private bool _hasProviderSnapshot;
        private bool _disposed;

        public event Action<PrivacyConsentServiceSnapshot> Changed;

        public PrivacyConsentServiceSnapshot Current
        {
            get
            {
                lock (_sync)
                {
                    return _current;
                }
            }
        }

        public PrivacyConsentService(
            IPrivacyConsentProvider provider,
            IReadOnlyList<PrivacyConsentDefinition> purposes)
        {
            _provider = provider
                ?? throw new ArgumentNullException(nameof(provider));
            _purposes = CopyPurposes(purposes, out _purposesById);
            _current = new PrivacyConsentServiceSnapshot(
                PrivacyConsentServiceState.Uninitialized,
                _records);
            _provider.Changed += HandleProviderChanged;
        }

        public bool CanCollect(string purposeId)
        {
            ThrowIfDisposed();
            string normalized = PrivacyPurposeId.Require(purposeId);

            lock (_sync)
            {
                if (!_purposesById.ContainsKey(normalized))
                {
                    throw new ArgumentException(
                        $"Privacy purpose '{normalized}' is not in the catalog.",
                        nameof(purposeId));
                }

                return _current.State ==
                           PrivacyConsentServiceState.Ready &&
                       _recordsById.TryGetValue(
                           normalized,
                           out PrivacyConsentRecord record) &&
                       record.CanCollect;
            }
        }

        public void Dispose()
        {
            PrivacyConsentServiceSnapshot snapshot;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                snapshot = SetStateLocked(
                    PrivacyConsentServiceState.Disposed,
                    string.Empty);
            }

            _provider.Changed -= HandleProviderChanged;
            _lifetime.Cancel();
            _lifetime.Dispose();
            InvokeSafely(Changed, snapshot);
        }

        private PrivacyConsentProviderSnapshot RequireProviderSnapshot()
        {
            return _provider.Current
                ?? throw new InvalidOperationException(
                    "Privacy consent provider returned no snapshot.");
        }

        private void HandleProviderChanged(
            PrivacyConsentProviderSnapshot providerSnapshot)
        {
            if (providerSnapshot == null)
            {
                return;
            }

            if (!providerSnapshot.IsInitialized)
            {
                PrivacyConsentServiceSnapshot unavailableSnapshot;

                lock (_sync)
                {
                    if (_disposed ||
                        _current.State ==
                            PrivacyConsentServiceState.Uninitialized ||
                        _current.State ==
                            PrivacyConsentServiceState.Initializing)
                    {
                        return;
                    }

                    unavailableSnapshot = SetFailureLocked(
                        string.IsNullOrWhiteSpace(providerSnapshot.LastError)
                            ? "Privacy consent provider is not initialized."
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
                PrivacyConsentServiceSnapshot snapshot;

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

        private PrivacyConsentServiceSnapshot ApplyProviderSnapshot(
            PrivacyConsentProviderSnapshot providerSnapshot)
        {
            if (!providerSnapshot.IsInitialized)
            {
                throw new InvalidOperationException(
                    "Privacy consent provider snapshot is not initialized.");
            }

            lock (_sync)
            {
                if (_disposed)
                {
                    return _current;
                }

                Dictionary<string, PrivacyConsentRecord> supplied =
                    IndexProviderRecords(providerSnapshot.Records);
                var ordered = new PrivacyConsentRecord[_purposes.Count];
                var indexed = new Dictionary<string, PrivacyConsentRecord>(
                    StringComparer.Ordinal);
                bool degraded = providerSnapshot.IsDegraded;

                for (int index = 0; index < _purposes.Count; index++)
                {
                    string id = _purposes[index].Id;

                    if (!supplied.TryGetValue(
                            id,
                            out PrivacyConsentRecord record))
                    {
                        throw new InvalidOperationException(
                            $"Privacy consent provider omitted purpose '{id}'.");
                    }

                    if (record.Status == PrivacyConsentStatus.Unknown)
                    {
                        degraded = true;
                    }

                    ordered[index] = record;
                    indexed.Add(id, record);
                }

                _records = Array.AsReadOnly(ordered);
                _recordsById = indexed;
                _hasProviderSnapshot = true;

                return SetStateLocked(
                    degraded
                        ? PrivacyConsentServiceState.Degraded
                        : PrivacyConsentServiceState.Ready,
                    providerSnapshot.LastError);
            }
        }

        private Dictionary<string, PrivacyConsentRecord>
            IndexProviderRecords(
                IReadOnlyList<PrivacyConsentRecord> records)
        {
            if (records == null)
            {
                throw new InvalidOperationException(
                    "Privacy consent provider records are missing.");
            }

            var indexed = new Dictionary<string, PrivacyConsentRecord>(
                StringComparer.Ordinal);

            for (int index = 0; index < records.Count; index++)
            {
                PrivacyConsentRecord record = records[index]
                    ?? throw new InvalidOperationException(
                        $"Privacy consent record at index {index} is null.");

                if (!_purposesById.ContainsKey(record.PurposeId))
                {
                    throw new InvalidOperationException(
                        $"Privacy consent provider returned unknown purpose " +
                        $"'{record.PurposeId}'.");
                }

                if (!indexed.TryAdd(record.PurposeId, record))
                {
                    throw new InvalidOperationException(
                        $"Privacy consent provider returned duplicate purpose " +
                        $"'{record.PurposeId}'.");
                }
            }

            return indexed;
        }

        private PrivacyConsentServiceSnapshot SetFailureLocked(
            string message)
        {
            return SetStateLocked(
                _hasProviderSnapshot
                    ? PrivacyConsentServiceState.Degraded
                    : PrivacyConsentServiceState.Failed,
                string.IsNullOrWhiteSpace(message)
                    ? "Privacy consent provider failed."
                    : message);
        }

        private PrivacyConsentServiceSnapshot SetStateLocked(
            PrivacyConsentServiceState state,
            string error)
        {
            _current = new PrivacyConsentServiceSnapshot(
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
                        nameof(PrivacyConsentService));
                }
            }
        }

        private void NotifyChanged(PrivacyConsentServiceSnapshot snapshot)
        {
            if (snapshot.State != PrivacyConsentServiceState.Disposed)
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
                    // Observers must not corrupt consent ownership.
                }
            }
        }

        private static IReadOnlyList<PrivacyConsentDefinition> CopyPurposes(
            IReadOnlyList<PrivacyConsentDefinition> purposes,
            out Dictionary<string, PrivacyConsentDefinition> byId)
        {
            if (purposes == null || purposes.Count == 0)
            {
                throw new ArgumentException(
                    "Privacy Consent requires at least one purpose.",
                    nameof(purposes));
            }

            var copy = new PrivacyConsentDefinition[purposes.Count];
            byId = new Dictionary<string, PrivacyConsentDefinition>(
                StringComparer.Ordinal);

            for (int index = 0; index < purposes.Count; index++)
            {
                PrivacyConsentDefinition purpose = purposes[index]
                    ?? throw new ArgumentException(
                        $"Privacy consent purpose at index {index} is null.",
                        nameof(purposes));

                if (!byId.TryAdd(purpose.Id, purpose))
                {
                    throw new ArgumentException(
                        $"Duplicate privacy purpose id '{purpose.Id}'.",
                        nameof(purposes));
                }

                copy[index] = purpose;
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
}
