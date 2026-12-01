using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.AppLovinMAX;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    internal sealed partial class MaxAdvertisingGateway :
        IAdvertisingGateway,
        IAdvertisingConsentOwnershipAwareGateway,
        IAdvertisingProviderGateway,
        IMaxAdvertisingEventSource
    {
        public const string ProviderId = "applovin_max";

        public string ProviderKey => ProviderId;

        private readonly object _sync = new object();
        private readonly IReadOnlyDictionary<string,
            MaxAdvertisingPlacementConfiguration> _configurationByPlacementId;
        private readonly CancellationTokenSource _lifetime =
            new CancellationTokenSource();
        private readonly CancellationToken _lifetimeToken;
        private readonly List<MaxAdvertisingPlacement> _placements =
            new List<MaxAdvertisingPlacement>();
        private readonly Dictionary<string, MaxAdvertisingPlacement>
            _placementById = new Dictionary<string, MaxAdvertisingPlacement>(
                StringComparer.Ordinal);
        private readonly Dictionary<string, MaxAdvertisingPlacement>
            _placementByAdUnitId =
                new Dictionary<string, MaxAdvertisingPlacement>(
                    StringComparer.Ordinal);

        private TaskCompletionSource<bool> _sdkInitializationCompletion;
        private MaxAdvertisingPendingShow _pendingShow;
        private bool _isInitialized;
        private bool _isDegraded;
        private bool _canRequestAds;
        private bool _ownsAdvertisingConsent;
        private AdvertisingConsentStatus _consentStatus =
            AdvertisingConsentStatus.Unknown;
        private string _lastError = string.Empty;
        private bool _disposed;

        public event Action<AdvertisingGatewaySnapshot> Changed;
        public event Action<AdvertisingImpression> ImpressionRecorded;
        public event Action<AdvertisingClick> ClickRecorded;
        public event Action<AdvertisingRevenue> RevenuePaid;
        public event Action<AdvertisingFailure> FailureReported;

        public AdvertisingGatewaySnapshot Current
        {
            get
            {
                lock (_sync)
                {
                    return CreateSnapshotLocked();
                }
            }
        }

        public MaxAdvertisingGateway(
            IReadOnlyDictionary<string, MaxAdvertisingPlacementConfiguration>
                configurationByPlacementId)
        {
            if (configurationByPlacementId == null ||
                configurationByPlacementId.Count == 0)
            {
                throw new ArgumentException(
                    "MAX advertising requires placement options.",
                    nameof(configurationByPlacementId));
            }

            var configurations =
                new Dictionary<string, MaxAdvertisingPlacementConfiguration>(
                    StringComparer.Ordinal);

            foreach (KeyValuePair<string, MaxAdvertisingPlacementConfiguration>
                     pair in configurationByPlacementId)
            {
                configurations.Add(
                    AdvertisingPlacementId.Require(pair.Key),
                    pair.Value ?? throw new ArgumentException(
                        $"MAX placement configuration for '{pair.Key}' is missing.",
                        nameof(configurationByPlacementId)));
            }

            _lifetimeToken = _lifetime.Token;
            _configurationByPlacementId = configurations;
            SubscribeCallbacks();
        }

        public void ConfigureConsentOwnership(
            bool ownsAdvertisingConsent)
        {
            lock (_sync)
            {
                ThrowIfDisposedLocked();

                if (_sdkInitializationCompletion != null || _isInitialized)
                {
                    throw new InvalidOperationException(
                        "MAX consent ownership must be configured before SDK initialization.");
                }

                _ownsAdvertisingConsent = ownsAdvertisingConsent;
            }
        }

        public void Dispose()
        {
            List<MaxAdvertisingPlacement> adViews;
            MaxAdvertisingPendingShow pendingShow;
            TaskCompletionSource<bool> initialization;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _isInitialized = false;
                _canRequestAds = false;
                pendingShow = _pendingShow;
                _pendingShow = null;
                initialization = _sdkInitializationCompletion;
                _sdkInitializationCompletion = null;
                adViews = new List<MaxAdvertisingPlacement>();

                for (int index = 0; index < _placements.Count; index++)
                {
                    MaxAdvertisingPlacement placement = _placements[index];
                    placement.RetryGeneration++;

                    if (placement.IsCreated && placement.Definition.IsDisplay)
                    {
                        placement.IsCreated = false;
                        placement.IsVisible = false;
                        adViews.Add(placement);
                    }
                }
            }

            initialization?.TrySetException(new ObjectDisposedException(nameof(MaxAdvertisingGateway)));
            pendingShow?.Completion.TrySetResult(CreateShowResult(pendingShow,
                pendingShow.RewardEarned ? AdvertisingShowStatus.RewardEarned : AdvertisingShowStatus.Failed,
                "MAX advertising gateway was disposed."));

            var failures = new List<Exception>();
            AttemptCleanup(UnsubscribeCallbacks, failures);
            AttemptCleanup(_lifetime.Cancel, failures);
            AttemptCleanup(() =>
            {
                if (PlayerLoopHelper.IsMainThread)
                {
                    DestroyAdViews(adViews);
                }
                else
                {
                    UniTask.Post(() => DestroyAdViews(adViews));
                }
            }, failures);
            AttemptCleanup(_lifetime.Dispose, failures);

            if (failures.Count > 0)
            {
                throw new AggregateException("MAX advertising gateway cleanup failed.", failures);
            }
        }

        private static void AttemptCleanup(Action action, List<Exception> failures)
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }
        }

        private AdvertisingGatewaySnapshot CreateSnapshotLocked()
        {
            var snapshots = new AdvertisingPlacementSnapshot[
                _placements.Count];

            for (int index = 0; index < _placements.Count; index++)
            {
                snapshots[index] = _placements[index].CreateSnapshot();
            }

            return new AdvertisingGatewaySnapshot(
                _isInitialized,
                _isDegraded,
                _consentStatus,
                _canRequestAds,
                snapshots,
                _lastError);
        }

        private void NotifyChanged()
        {
            AdvertisingGatewaySnapshot snapshot;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                snapshot = CreateSnapshotLocked();
            }

            InvokeSafely(Changed, snapshot);
        }

        private void InvokeSafely<T>(Action<T> handlers, T value)
        {
            if (handlers == null)
            {
                return;
            }

            Delegate[] invocationList = handlers.GetInvocationList();

            for (int index = 0; index < invocationList.Length; index++)
            {
                lock (_sync)
                {
                    if (_disposed)
                    {
                        return;
                    }
                }

                try
                {
                    ((Action<T>)invocationList[index]).Invoke(value);
                }
                catch
                {
                    // Provider callbacks must remain isolated from observers.
                }
            }
        }

        private void ReportFailure(AdvertisingFailure failure)
        {
            InvokeSafely(FailureReported, failure);
        }

        private static void DispatchToMainThread(Action action)
        {
            if (PlayerLoopHelper.IsMainThread)
            {
                action();
                return;
            }

            UniTask.Post(action);
        }

        private static AdvertisingShowResult CreateShowResult(
            MaxAdvertisingPendingShow pendingShow,
            AdvertisingShowStatus status,
            string message = null)
        {
            return new AdvertisingShowResult(
                pendingShow.Request.RequestId,
                pendingShow.Placement.Definition.Id,
                status,
                message);
        }

        private void ThrowIfDisposed()
        {
            lock (_sync)
            {
                ThrowIfDisposedLocked();
            }
        }

        private void ThrowIfDisposedLocked()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(MaxAdvertisingGateway));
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

            var cancellation = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);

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

        private static async Task<T> WaitForCallerAsync<T>(
            Task<T> task,
            CancellationToken cancellationToken)
        {
            await WaitForCallerAsync((Task)task, cancellationToken)
                .ConfigureAwait(false);
            return await task.ConfigureAwait(false);
        }
    }
}
