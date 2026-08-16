using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Privacy
{
    public sealed class CompositePrivacyConsentProviderRegistration
    {
        public IPrivacyConsentProvider Provider { get; }
        public IReadOnlyList<PrivacyConsentDefinition> Purposes { get; }
        public bool CanPresentConsentUi { get; }

        public CompositePrivacyConsentProviderRegistration(
            IPrivacyConsentProvider provider,
            IReadOnlyList<PrivacyConsentDefinition> purposes)
            : this(provider, purposes, true)
        {
        }

        public CompositePrivacyConsentProviderRegistration(
            IPrivacyConsentProvider provider,
            IReadOnlyList<PrivacyConsentDefinition> purposes,
            bool canPresentConsentUi)
        {
            Provider = provider
                ?? throw new ArgumentNullException(nameof(provider));

            if (purposes == null || purposes.Count == 0)
            {
                throw new ArgumentException(
                    "A composite Privacy provider registration requires " +
                    "at least one purpose.",
                    nameof(purposes));
            }

            var copy = new PrivacyConsentDefinition[purposes.Count];
            var ids = new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < purposes.Count; index++)
            {
                PrivacyConsentDefinition purpose = purposes[index]
                    ?? throw new ArgumentException(
                        $"Privacy purpose at index {index} is missing.",
                        nameof(purposes));

                if (!ids.Add(purpose.Id))
                {
                    throw new ArgumentException(
                        $"Privacy purpose '{purpose.Id}' is duplicated in " +
                        "one composite registration.",
                        nameof(purposes));
                }

                copy[index] = purpose;
            }

            Purposes = Array.AsReadOnly(copy);
            CanPresentConsentUi = canPresentConsentUi;
        }
    }

    public sealed class CompositePrivacyConsentProvider :
        IPrivacyConsentProvider,
        IPrivacyConsentDecisionProvider
    {
        private readonly object _sync = new object();
        private readonly CompositePrivacyConsentProviderRegistration[]
            _registrations;
        private readonly Dictionary<string, int> _registrationByPurpose;

        private PrivacyConsentProviderSnapshot _current =
            PrivacyConsentProviderSnapshot.Uninitialized();
        private bool _disposed;

        public event Action<PrivacyConsentProviderSnapshot> Changed;

        public PrivacyConsentProviderSnapshot Current
        {
            get
            {
                lock (_sync)
                {
                    return _current;
                }
            }
        }

        public CompositePrivacyConsentProvider(
            IReadOnlyList<CompositePrivacyConsentProviderRegistration>
                registrations)
        {
            if (registrations == null || registrations.Count == 0)
            {
                throw new ArgumentException(
                    "Composite Privacy requires at least one provider.",
                    nameof(registrations));
            }

            _registrations =
                new CompositePrivacyConsentProviderRegistration[
                    registrations.Count];
            _registrationByPurpose = new Dictionary<string, int>(
                StringComparer.Ordinal);
            int interactiveRegistrationIndex = -1;

            for (int index = 0; index < registrations.Count; index++)
            {
                CompositePrivacyConsentProviderRegistration registration =
                    registrations[index]
                    ?? throw new ArgumentException(
                        $"Composite provider at index {index} is missing.",
                        nameof(registrations));

                _registrations[index] = registration;

                if (registration.CanPresentConsentUi)
                {
                    if (interactiveRegistrationIndex >= 0)
                    {
                        throw new ArgumentException(
                            "Composite Privacy cannot contain more than " +
                            "one provider that presents consent UI.",
                            nameof(registrations));
                    }

                    interactiveRegistrationIndex = index;
                }

                for (int purposeIndex = 0;
                     purposeIndex < registration.Purposes.Count;
                     purposeIndex++)
                {
                    string id = registration.Purposes[purposeIndex].Id;

                    if (!_registrationByPurpose.TryAdd(id, index))
                    {
                        throw new ArgumentException(
                            $"Privacy purpose '{id}' is owned by more than " +
                            "one provider.",
                            nameof(registrations));
                    }
                }

            }

            for (int index = 0; index < _registrations.Length; index++)
            {
                _registrations[index].Provider.Changed +=
                    HandleProviderChanged;
            }
        }

        public async Task InitializeAsync(
            IReadOnlyList<PrivacyConsentDefinition> purposes,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ValidateCoverage(purposes);

            for (int index = 0; index < _registrations.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                CompositePrivacyConsentProviderRegistration registration =
                    _registrations[index];
                await registration.Provider.InitializeAsync(
                        registration.Purposes,
                        cancellationToken)
                    .ConfigureAwait(false);
            }

            Publish(CreateAggregateSnapshot());
        }

        public async Task RefreshAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            for (int index = 0; index < _registrations.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await _registrations[index].Provider.RefreshAsync(
                        cancellationToken)
                    .ConfigureAwait(false);
            }

            Publish(CreateAggregateSnapshot());
        }

        public Task RequestConsentAsync(
            CancellationToken cancellationToken = default)
        {
            return RunInteractiveAsync(
                showOptions: false,
                cancellationToken);
        }

        public Task ShowPrivacyOptionsAsync(
            CancellationToken cancellationToken = default)
        {
            return RunInteractiveAsync(
                showOptions: true,
                cancellationToken);
        }

        public async Task SetConsentAsync(
            string purposeId,
            PrivacyConsentStatus status,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            string normalized = PrivacyPurposeId.Require(purposeId);

            if (!_registrationByPurpose.TryGetValue(
                    normalized,
                    out int registrationIndex))
            {
                throw new ArgumentException(
                    $"Privacy purpose '{normalized}' is not owned by the " +
                    "composite provider.",
                    nameof(purposeId));
            }

            IPrivacyConsentProvider provider =
                _registrations[registrationIndex].Provider;

            if (!(provider is IPrivacyConsentDecisionProvider decisions))
            {
                throw new NotSupportedException(
                    $"Privacy purpose '{normalized}' is owned by provider " +
                    $"'{provider.GetType().Name}', which does not accept " +
                    "app-owned decisions.");
            }

            await decisions.SetConsentAsync(
                    normalized,
                    status,
                    cancellationToken)
                .ConfigureAwait(false);
            Publish(CreateAggregateSnapshot());
        }

        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _current = PrivacyConsentProviderSnapshot.Uninitialized();
            }

            for (int index = _registrations.Length - 1;
                 index >= 0;
                 index--)
            {
                IPrivacyConsentProvider provider =
                    _registrations[index].Provider;
                provider.Changed -= HandleProviderChanged;
                provider.Dispose();
            }
        }

        private async Task RunInteractiveAsync(
            bool showOptions,
            CancellationToken cancellationToken)
        {
            ThrowIfDisposed();

            for (int index = 0; index < _registrations.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                CompositePrivacyConsentProviderRegistration registration =
                    _registrations[index];

                if (!registration.CanPresentConsentUi)
                {
                    continue;
                }

                IPrivacyConsentProvider provider = registration.Provider;
                Task operation = showOptions
                    ? provider.ShowPrivacyOptionsAsync(cancellationToken)
                    : provider.RequestConsentAsync(cancellationToken);
                await operation.ConfigureAwait(false);
            }

            Publish(CreateAggregateSnapshot());
        }

        private void HandleProviderChanged(
            PrivacyConsentProviderSnapshot snapshot)
        {
            if (snapshot == null)
            {
                return;
            }

            try
            {
                Publish(CreateAggregateSnapshot());
            }
            catch
            {
                // The owner operation publishes the actionable failure.
            }
        }

        private PrivacyConsentProviderSnapshot CreateAggregateSnapshot()
        {
            ThrowIfDisposed();
            var records = new List<PrivacyConsentRecord>(
                _registrationByPurpose.Count);
            bool initialized = true;
            bool degraded = false;
            string lastError = string.Empty;

            for (int index = 0; index < _registrations.Length; index++)
            {
                CompositePrivacyConsentProviderRegistration registration =
                    _registrations[index];
                PrivacyConsentProviderSnapshot child =
                    registration.Provider.Current
                    ?? throw new InvalidOperationException(
                        $"Privacy provider '{registration.Provider.GetType().Name}' " +
                        "returned no snapshot.");

                initialized &= child.IsInitialized;
                degraded |= child.IsDegraded;

                if (!string.IsNullOrWhiteSpace(child.LastError))
                {
                    lastError = string.IsNullOrEmpty(lastError)
                        ? child.LastError
                        : lastError + " | " + child.LastError;
                }

                if (!child.IsInitialized)
                {
                    continue;
                }

                var supplied = new Dictionary<string, PrivacyConsentRecord>(
                    StringComparer.Ordinal);

                for (int recordIndex = 0;
                     recordIndex < child.Records.Count;
                     recordIndex++)
                {
                    PrivacyConsentRecord record = child.Records[recordIndex]
                        ?? throw new InvalidOperationException(
                            "A child Privacy provider returned a null record.");

                    if (!supplied.TryAdd(record.PurposeId, record))
                    {
                        throw new InvalidOperationException(
                            $"Privacy provider returned duplicate purpose " +
                            $"'{record.PurposeId}'.");
                    }
                }

                for (int purposeIndex = 0;
                     purposeIndex < registration.Purposes.Count;
                     purposeIndex++)
                {
                    string id = registration.Purposes[purposeIndex].Id;

                    if (!supplied.TryGetValue(
                            id,
                            out PrivacyConsentRecord record))
                    {
                        throw new InvalidOperationException(
                            $"Privacy provider omitted purpose '{id}'.");
                    }

                    degraded |= record.Status == PrivacyConsentStatus.Unknown;
                    records.Add(record);
                }

                if (supplied.Count != registration.Purposes.Count)
                {
                    throw new InvalidOperationException(
                        $"Privacy provider '{registration.Provider.GetType().Name}' " +
                        "returned a purpose outside its ownership scope.");
                }
            }

            return new PrivacyConsentProviderSnapshot(
                initialized,
                degraded,
                records,
                lastError);
        }

        private void ValidateCoverage(
            IReadOnlyList<PrivacyConsentDefinition> purposes)
        {
            if (purposes == null ||
                purposes.Count != _registrationByPurpose.Count)
            {
                throw new InvalidOperationException(
                    "Composite Privacy provider coverage does not match the catalog.");
            }

            for (int index = 0; index < purposes.Count; index++)
            {
                PrivacyConsentDefinition purpose = purposes[index]
                    ?? throw new InvalidOperationException(
                        $"Privacy purpose at index {index} is missing.");

                if (!_registrationByPurpose.ContainsKey(purpose.Id))
                {
                    throw new InvalidOperationException(
                        $"No Privacy provider owns purpose '{purpose.Id}'.");
                }
            }
        }

        private void Publish(PrivacyConsentProviderSnapshot snapshot)
        {
            Action<PrivacyConsentProviderSnapshot> handlers;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _current = snapshot;
                handlers = Changed;
            }

            if (handlers == null)
            {
                return;
            }

            Delegate[] invocationList = handlers.GetInvocationList();

            for (int index = 0; index < invocationList.Length; index++)
            {
                try
                {
                    ((Action<PrivacyConsentProviderSnapshot>)
                        invocationList[index]).Invoke(snapshot);
                }
                catch
                {
                    // Observers must not corrupt provider ownership.
                }
            }
        }

        private void ThrowIfDisposed()
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    throw new ObjectDisposedException(
                        nameof(CompositePrivacyConsentProvider));
                }
            }
        }
    }
}
