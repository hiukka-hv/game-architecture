using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.AdMob
{
    internal sealed partial class AdMobAdvertisingGateway :
        IAdvertisingGateway,
        IAdvertisingConsentOwnershipAwareGateway,
        IAdvertisingNativeOverlayGateway,
        IAdvertisingProviderGateway,
        IAdMobAdvertisingEventSource
    {
        public const string ProviderId = "admob";

        private readonly object _sync = new object();
        private readonly IReadOnlyDictionary<string,
            AdMobAdvertisingPlacementConfiguration> _configurationById;
        private readonly List<AdMobAdvertisingPlacement> _placements = new();
        private readonly Dictionary<string, AdMobAdvertisingPlacement>
            _placementById = new(StringComparer.Ordinal);
        private readonly CancellationTokenSource _lifetime = new();
        private readonly AdMobUnityMainThread _mainThread;

        private bool _isInitialized;
        private bool _isDegraded;
        private bool _canRequestAds;
        private bool _ownsAdvertisingConsent;
        private AdvertisingConsentStatus _consentStatus =
            AdvertisingConsentStatus.Unavailable;
        private string _lastError = string.Empty;
        private AdMobPendingShow _pendingShow;
        private Task _initializationTask;
        private bool _disposed;

        public string ProviderKey => ProviderId;

        public event Action<AdvertisingGatewaySnapshot> Changed;
        public event Action<AdvertisingImpression> ImpressionRecorded;
        public event Action<AdvertisingClick> ClickRecorded;
        public event Action<AdvertisingRevenue> RevenuePaid;
        public event Action<AdvertisingFailure> FailureReported;

        public event Action<AdMobAdEvent> AdLoaded;
        public event Action<AdMobAdErrorEvent> AdLoadFailed;
        public event Action<AdMobAdPaidEvent> AdPaid;
        public event Action<AdMobAdEvent> AdImpressionRecorded;
        public event Action<AdMobAdEvent> AdClicked;
        public event Action<AdMobAdEvent> AdFullScreenContentOpened;
        public event Action<AdMobAdEvent> AdFullScreenContentClosed;
        public event Action<AdMobAdErrorEvent> AdFullScreenContentFailed;
        public event Action<AdMobRewardEvent> UserEarnedReward;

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

        public AdMobAdvertisingGateway(
            IReadOnlyDictionary<string,
                AdMobAdvertisingPlacementConfiguration> configurationById)
        {
            if (configurationById == null || configurationById.Count == 0)
            {
                throw new ArgumentException(
                    "AdMob advertising requires placement options.",
                    nameof(configurationById));
            }

            _configurationById = configurationById;
            _mainThread = new AdMobUnityMainThread();
        }

        public void ConfigureConsentOwnership(
            bool ownsAdvertisingConsent)
        {
            lock (_sync)
            {
                ThrowIfDisposedLocked();

                if (_initializationTask != null || _isInitialized)
                {
                    throw new InvalidOperationException(
                        "AdMob consent ownership must be configured before SDK initialization.");
                }

                _ownsAdvertisingConsent = ownsAdvertisingConsent;
            }
        }

        public Task InitializeAsync(
            IReadOnlyList<AdvertisingPlacementDefinition> placements,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            lock (_sync)
            {
                if (_initializationTask == null)
                {
                    _initializationTask = InitializeOwnedAsync(placements);
                }
            }

            return WaitForCallerAsync(_initializationTask, cancellationToken);
        }

        private async Task InitializeOwnedAsync(
            IReadOnlyList<AdvertisingPlacementDefinition> definitions)
        {
            var completion = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);

            lock (_sync)
            {
                if (_placements.Count != 0)
                {
                    throw new InvalidOperationException(
                        "AdMob advertising initialization cannot be repeated with a different placement set.");
                }

                if (definitions == null ||
                    definitions.Count != _configurationById.Count)
                {
                    throw new ArgumentException(
                        "AdMob advertising placement definitions do not match provider bindings.",
                        nameof(definitions));
                }

                for (int index = 0; index < definitions.Count; index++)
                {
                    AdvertisingPlacementDefinition definition =
                        definitions[index];
                    if (!_configurationById.TryGetValue(
                            definition.Id,
                            out AdMobAdvertisingPlacementConfiguration config))
                    {
                        throw new InvalidOperationException(
                            $"AdMob has no configuration for placement '{definition.Id}'.");
                    }

                    string adUnitId = ResolveAdUnitId(config);
                    var placement = new AdMobAdvertisingPlacement(
                        definition,
                        adUnitId,
                        config.Options);
                    _placements.Add(placement);
                    _placementById.Add(definition.Id, placement);
                }
            }

            using (_lifetime.Token.Register(
                       () => completion.TrySetCanceled(_lifetime.Token)))
            {
                await _mainThread.RunAsync(
                    () => MobileAds.Initialize(
                        status => completion.TrySetResult(status != null)),
                    _lifetime.Token);

                bool initialized = await completion.Task;
                bool canRequestAds = !_ownsAdvertisingConsent ||
                    await _mainThread.RunAsync(
                        ConsentInformation.CanRequestAds,
                        _lifetime.Token);
                AdvertisingConsentStatus consentStatus =
                    _ownsAdvertisingConsent
                        ? await _mainThread.RunAsync(
                            () => GoogleUmpAdvertisingConsentStateResolver
                                .Resolve(
                                    ConsentInformation.ConsentStatus,
                                    canRequestAds),
                            _lifetime.Token)
                        : AdvertisingConsentStatus.NotRequired;
                CompleteInitialization(
                    initialized,
                    canRequestAds,
                    consentStatus);
            }
        }

        private void CompleteInitialization(
            bool initialized,
            bool canRequestAds,
            AdvertisingConsentStatus consentStatus)
        {
            lock (_sync)
            {
                ThrowIfDisposedLocked();
                _isInitialized = initialized;
                _consentStatus = consentStatus;
                _canRequestAds = initialized && canRequestAds;
                _isDegraded = !initialized || !_canRequestAds;
                _lastError = !initialized
                    ? "Google Mobile Ads SDK initialization returned no status."
                    : !_canRequestAds
                        ? "Google UMP consent is unresolved. Complete the " +
                          "Primary CMP flow before requesting AdMob ads."
                        : string.Empty;
            }

            NotifyChanged();
            if (!initialized)
            {
                ReportFailure(
                    new AdvertisingFailure(
                        string.Empty,
                        ProviderId,
                        AdvertisingFailureStage.Initialization,
                        "InitializationFailed",
                        _lastError));
                throw new InvalidOperationException(_lastError);
            }

            for (int index = 0; index < _placements.Count; index++)
            {
                if (_placements[index].Definition.AutoPreload)
                {
                    _ = ObservePreloadAsync(
                        _placements[index].Definition.Id);
                }
            }
        }

        private async Task ObservePreloadAsync(string placementId)
        {
            try
            {
                await PreloadAsync(placementId, _lifetime.Token);
            }
            catch (OperationCanceledException)
            {
                // Lifetime cancellation is a normal shutdown path.
            }
            catch (Exception exception)
            {
                ReportFailure(
                    new AdvertisingFailure(
                        placementId,
                        ProviderId,
                        AdvertisingFailureStage.Load,
                        exception.GetType().Name,
                        exception.Message));
            }
        }

        public void Dispose()
        {
            AdMobAdvertisingPlacement[] placements;
            AdMobPendingShow pending;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _isInitialized = false;
                _canRequestAds = false;
                _consentStatus = AdvertisingConsentStatus.Unavailable;
                pending = _pendingShow;
                _pendingShow = null;
                placements = _placements.ToArray();
                _placements.Clear();
                _placementById.Clear();
            }

            _lifetime.Cancel();
            pending?.Completion.TrySetResult(
                new AdvertisingShowResult(
                    pending.Request.RequestId,
                    pending.Placement.Definition.Id,
                    AdvertisingShowStatus.Failed,
                    "AdMob advertising gateway was disposed."));

            _mainThread.Post(
                () =>
                {
                    for (int index = 0; index < placements.Length; index++)
                    {
                        DestroyAd(placements[index]);
                    }
                });

            for (int index = 0; index < placements.Length; index++)
            {
                placements[index].LoadCompletion?.TrySetResult(
                    FailedOperation(
                        placements[index],
                        "AdMob advertising gateway was disposed."));
            }

            _lifetime.Dispose();
        }

        private AdvertisingGatewaySnapshot CreateSnapshotLocked()
        {
            var snapshots = new AdvertisingPlacementSnapshot[_placements.Count];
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

        private static string ResolveAdUnitId(
            AdMobAdvertisingPlacementConfiguration configuration)
        {
#if UNITY_IOS
            return configuration.AppleAdUnitId;
#else
            return configuration.AndroidAdUnitId;
#endif
        }

        private AdMobAdvertisingPlacement RequirePlacement(string placementId)
        {
            string normalized = AdvertisingPlacementId.Require(placementId);
            lock (_sync)
            {
                ThrowIfDisposedLocked();
                if (_placementById.TryGetValue(
                        normalized,
                        out AdMobAdvertisingPlacement placement))
                {
                    return placement;
                }
            }

            throw new ArgumentException(
                $"AdMob placement '{normalized}' is not configured.",
                nameof(placementId));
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
                throw new ObjectDisposedException(nameof(AdMobAdvertisingGateway));
            }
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
                    // Provider observers cannot corrupt ad ownership.
                }
            }
        }

        private void ReportFailure(AdvertisingFailure failure) =>
            InvokeSafely(FailureReported, failure);

        private static async Task WaitForCallerAsync(
            Task task,
            CancellationToken cancellationToken)
        {
            if (!cancellationToken.CanBeCanceled || task.IsCompleted)
            {
                await task;
                return;
            }

            var canceled = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            using (cancellationToken.Register(
                       () => canceled.TrySetResult(true)))
            {
                if (task != await Task.WhenAny(task, canceled.Task))
                {
                    throw new OperationCanceledException(cancellationToken);
                }
            }

            await task;
        }

        private static async Task<T> WaitForCallerAsync<T>(
            Task<T> task,
            CancellationToken cancellationToken)
        {
            await WaitForCallerAsync((Task)task, cancellationToken);
            return await task;
        }
    }

    internal sealed class AdMobPendingShow
    {
        public AdMobAdvertisingPlacement Placement { get; }
        public AdvertisingShowRequest Request { get; }
        public TaskCompletionSource<AdvertisingShowResult> Completion { get; }
        public bool RewardEarned { get; set; }

        public AdMobPendingShow(
            AdMobAdvertisingPlacement placement,
            AdvertisingShowRequest request)
        {
            Placement = placement;
            Request = request;
            Completion = new TaskCompletionSource<AdvertisingShowResult>(
                TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }
}
