using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Analytics
{
    /// <summary>
    /// Delivers the same analytics to several providers. Each provider keeps its own backlog of events and user
    /// properties it has not accepted yet, so a failing backend retries on its own without blocking the others or
    /// sending them duplicates. Fails only when every provider fails, so the service keeps the batch.
    /// Owns and disposes the providers. Calls must not overlap; <see cref="AnalyticsService"/> serializes them.
    /// </summary>
    public sealed class CompositeAnalyticsProvider : IAnalyticsProvider
    {
        public const int DefaultBacklogCapacity = 256;

        private readonly Member[] _members;
        private readonly int _backlogCapacity;
        private readonly Action<Exception> _reportFailure;
        private readonly Action<string> _reportProgress;
        private bool _collectionEnabled;
        private bool _disposed;

        /// <param name="reportFailure">Receives each failure of one provider that the composite absorbs.</param>
        public CompositeAnalyticsProvider(
            IReadOnlyList<IAnalyticsProvider> providers,
            Action<Exception> reportFailure,
            int backlogCapacity = DefaultBacklogCapacity,
            Action<string> reportProgress = null)
        {
            if (providers == null || providers.Count == 0)
            {
                throw new ArgumentException("A composite needs at least one analytics provider.", nameof(providers));
            }

            if (backlogCapacity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(backlogCapacity));
            }

            _reportFailure = reportFailure ?? throw new ArgumentNullException(nameof(reportFailure));
            _reportProgress = reportProgress;
            _backlogCapacity = backlogCapacity;
            _members = new Member[providers.Count];
            for (int index = 0; index < providers.Count; index++)
            {
                _members[index] = new Member(providers[index] ?? throw new ArgumentException(
                    $"Analytics provider {index} is missing.", nameof(providers)));
            }
        }

        /// <summary>Events one provider has not accepted yet; for diagnostics and tests.</summary>
        public int BacklogOf(int providerIndex) => _members[providerIndex].Backlog.Count;

        /// <summary>
        /// Rejects the event only when every provider rejects it. A provider that alone rejects it is reported
        /// and skipped when the event is sent, so its stricter rules never cost the others the event.
        /// </summary>
        public void ValidateEvent(AnalyticsEvent analyticsEvent) =>
            ValidateWithEach(member => member.Provider.ValidateEvent(analyticsEvent), "event");

        /// <summary>Same rule as <see cref="ValidateEvent"/>, for one user property.</summary>
        public void ValidateUserProperty(AnalyticsUserProperty property) =>
            ValidateWithEach(member => member.Provider.ValidateUserProperty(property), "user property");

        public async Task InitializeAsync(bool collectionEnabled, CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            _collectionEnabled = collectionEnabled;
            var failures = new List<Exception>();
            foreach (Member member in _members)
            {
                // A provider that fails here retries before its next call.
                await EnsureInitializedAsync(member, failures, cancellationToken).ConfigureAwait(false);
            }

            ThrowWhenAllFailed(failures, "initialize");
        }

        public async Task SetCollectionEnabledAsync(bool enabled, CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            _collectionEnabled = enabled;
            var failures = new List<Exception>();
            foreach (Member member in _members)
            {
                if (!enabled)
                {
                    // Data collected before consent was withdrawn is never sent later.
                    member.Backlog.Clear();
                    member.PendingProperties.Clear();
                }

                if (member.Initialized)
                {
                    await RunAsync(member, () => member.Provider.SetCollectionEnabledAsync(enabled, cancellationToken),
                        failures, cancellationToken).ConfigureAwait(false);
                }
            }

            if (!enabled && failures.Count > 0)
            {
                // Turning collection off must hold everywhere, so any failure is the caller's to retry.
                throw new AggregateException("An analytics provider did not stop collecting.", failures);
            }

            ThrowWhenAllFailed(failures, "change collection");
        }

        public async Task SendBatchAsync(
            IReadOnlyList<AnalyticsEvent> events,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            if (events == null)
            {
                throw new ArgumentNullException(nameof(events));
            }

            foreach (Member member in _members)
            {
                Append(member, events);
            }

            var failures = new List<Exception>();
            foreach (Member member in _members)
            {
                await DeliverBacklogAsync(member, failures, cancellationToken).ConfigureAwait(false);
            }

            if (failures.Count == _members.Length)
            {
                // Nobody took the batch: hand it back so the service keeps it, instead of holding it twice.
                foreach (Member member in _members)
                {
                    int appended = Math.Min(member.AppendedLast, member.Backlog.Count);
                    member.Backlog.RemoveRange(member.Backlog.Count - appended, appended);
                }

                throw new AggregateException("Every analytics provider failed to send the batch.", failures);
            }
        }

        public async Task ApplyUserPropertiesAsync(
            IReadOnlyList<AnalyticsUserProperty> properties,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            if (properties == null)
            {
                throw new ArgumentNullException(nameof(properties));
            }

            var failures = new List<Exception>();
            foreach (Member member in _members)
            {
                foreach (AnalyticsUserProperty property in properties)
                {
                    if (Accepts(member, () => member.Provider.ValidateUserProperty(property)))
                    {
                        member.PendingProperties[property.Name] = property;
                    }
                }

                await ApplyPendingPropertiesAsync(member, failures, cancellationToken).ConfigureAwait(false);
            }

            ThrowWhenAllFailed(failures, "apply user properties");
        }

        public async Task FlushAsync(CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            var failures = new List<Exception>();
            foreach (Member member in _members)
            {
                if (!await ApplyPendingPropertiesAsync(member, failures, cancellationToken).ConfigureAwait(false) ||
                    !await DeliverBacklogAsync(member, failures, cancellationToken).ConfigureAwait(false))
                {
                    continue;
                }

                await RunAsync(member, () => member.Provider.FlushAsync(cancellationToken), failures,
                    cancellationToken).ConfigureAwait(false);
            }

            ThrowWhenAllFailed(failures, "flush");
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            foreach (Member member in _members)
            {
                try
                {
                    member.Provider.Dispose();
                }
                catch (Exception exception)
                {
                    _reportFailure(Describe(member, exception));
                }
            }
        }

        private void Append(Member member, IReadOnlyList<AnalyticsEvent> events)
        {
            int appended = 0;
            foreach (AnalyticsEvent analyticsEvent in events)
            {
                if (Accepts(member, () => member.Provider.ValidateEvent(analyticsEvent)))
                {
                    member.Backlog.Add(analyticsEvent);
                    appended++;
                }
            }

            member.AppendedLast = appended;
            int overflow = member.Backlog.Count - _backlogCapacity;
            if (overflow <= 0)
            {
                return;
            }

            member.Backlog.RemoveRange(0, overflow);
            _reportFailure(new InvalidOperationException(
                $"{Name(member)} is behind by more than {_backlogCapacity} events; dropped the {overflow} oldest."));
        }

        private async Task<bool> DeliverBacklogAsync(
            Member member,
            List<Exception> failures,
            CancellationToken cancellationToken)
        {
            if (!await EnsureInitializedAsync(member, failures, cancellationToken).ConfigureAwait(false))
            {
                return false;
            }

            if (member.Backlog.Count == 0)
            {
                return true;
            }

            AnalyticsEvent[] batch = member.Backlog.ToArray();
            if (!await RunAsync(member, () => member.Provider.SendBatchAsync(batch, cancellationToken), failures,
                    cancellationToken).ConfigureAwait(false))
            {
                return false;
            }

            member.Backlog.RemoveRange(0, batch.Length);
            return true;
        }

        private async Task<bool> ApplyPendingPropertiesAsync(
            Member member,
            List<Exception> failures,
            CancellationToken cancellationToken)
        {
            if (member.PendingProperties.Count == 0)
            {
                return true;
            }

            if (!await EnsureInitializedAsync(member, failures, cancellationToken).ConfigureAwait(false))
            {
                return false;
            }

            var pending = new List<AnalyticsUserProperty>(member.PendingProperties.Values);
            if (!await RunAsync(member, () => member.Provider.ApplyUserPropertiesAsync(pending, cancellationToken),
                    failures, cancellationToken).ConfigureAwait(false))
            {
                return false;
            }

            foreach (AnalyticsUserProperty applied in pending)
            {
                if (member.PendingProperties.TryGetValue(applied.Name, out AnalyticsUserProperty current) &&
                    current.Equals(applied))
                {
                    member.PendingProperties.Remove(applied.Name);
                }
            }

            return true;
        }

        private async Task<bool> EnsureInitializedAsync(
            Member member,
            List<Exception> failures,
            CancellationToken cancellationToken)
        {
            if (member.Initialized)
            {
                return true;
            }

            bool collectionEnabled = _collectionEnabled;
            _reportProgress?.Invoke($"{Name(member)} initializing (collection {(collectionEnabled ? "on" : "off")}).");
            member.Initialized = await RunAsync(member,
                () => member.Provider.InitializeAsync(collectionEnabled, cancellationToken), failures,
                cancellationToken).ConfigureAwait(false);
            _reportProgress?.Invoke($"{Name(member)} {(member.Initialized ? "initialized" : "failed to initialize")}.");
            return member.Initialized;
        }

        /// <summary>Runs one provider call; a failure is reported and collected, cancellation propagates.</summary>
        private async Task<bool> RunAsync(
            Member member,
            Func<Task> operation,
            List<Exception> failures,
            CancellationToken cancellationToken)
        {
            try
            {
                await operation().ConfigureAwait(false);
                return true;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                Exception described = Describe(member, exception);
                failures.Add(described);
                _reportFailure(described);
                return false;
            }
        }

        private void ValidateWithEach(Action<Member> validate, string subject)
        {
            var rejections = new List<Exception>();
            foreach (Member member in _members)
            {
                try
                {
                    validate(member);
                }
                catch (Exception exception)
                {
                    rejections.Add(Describe(member, exception));
                }
            }

            if (rejections.Count == _members.Length)
            {
                throw rejections.Count == 1
                    ? rejections[0].InnerException
                    : new AggregateException($"Every analytics provider rejected the {subject}.", rejections);
            }

            foreach (Exception rejection in rejections)
            {
                _reportFailure(rejection);
            }
        }

        /// <summary>Whether one provider takes a value; its rejection was already reported on validation.</summary>
        private static bool Accepts(Member member, Action validate)
        {
            try
            {
                validate();
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private void ThrowWhenAllFailed(List<Exception> failures, string operation)
        {
            if (failures.Count > 0 && failures.Count >= _members.Length)
            {
                throw new AggregateException($"Every analytics provider failed to {operation}.", failures);
            }
        }

        private static Exception Describe(Member member, Exception exception) =>
            new InvalidOperationException($"{Name(member)}: {exception.Message}", exception);

        private static string Name(Member member) => member.Provider.GetType().Name;

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(CompositeAnalyticsProvider));
            }
        }

        private sealed class Member
        {
            internal Member(IAnalyticsProvider provider)
            {
                Provider = provider;
            }

            internal IAnalyticsProvider Provider { get; }
            internal List<AnalyticsEvent> Backlog { get; } = new List<AnalyticsEvent>();
            internal Dictionary<string, AnalyticsUserProperty> PendingProperties { get; } =
                new Dictionary<string, AnalyticsUserProperty>(StringComparer.Ordinal);
            internal bool Initialized { get; set; }
            internal int AppendedLast { get; set; }
        }
    }
}
