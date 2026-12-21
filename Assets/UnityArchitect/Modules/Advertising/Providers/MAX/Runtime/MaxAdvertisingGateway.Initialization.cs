using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using static UnityArchitect.Core.Async.TaskCancellation;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.AppLovinMAX;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    internal sealed partial class MaxAdvertisingGateway
    {
        public async Task InitializeAsync(
            IReadOnlyList<AdvertisingPlacementDefinition> placements,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();
            await UniTask.SwitchToMainThread(cancellationToken);

            Task initialization;
            TaskCompletionSource<bool> owner = null;
            bool refreshExisting;

            lock (_sync)
            {
                ThrowIfDisposedLocked();
                cancellationToken.ThrowIfCancellationRequested();
                refreshExisting = _isInitialized;

                if (!refreshExisting &&
                    _sdkInitializationCompletion == null)
                {
                    ConfigurePlacementsLocked(placements);
                    owner = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _sdkInitializationCompletion = owner;
                    _lastError = string.Empty;
                }

                initialization = refreshExisting
                    ? Task.CompletedTask
                    : _sdkInitializationCompletion.Task;
            }

            if (refreshExisting)
            {
                RefreshConsentStateMainThread();
                return;
            }

            if (owner != null)
            {
                _ = RunSdkInitializationAsync(owner, CreateAdUnitIdArray());
            }

            await WaitForCallerAsync(initialization, cancellationToken)
                .ConfigureAwait(false);
        }

        private void ConfigurePlacementsLocked(IReadOnlyList<AdvertisingPlacementDefinition> definitions)
        {
            if (definitions == null)
            {
                throw new ArgumentNullException(nameof(definitions));
            }

            var placements = new List<MaxAdvertisingPlacement>(definitions.Count);
            var byId = new Dictionary<string, MaxAdvertisingPlacement>(StringComparer.Ordinal);
            var byAdUnit = new Dictionary<string, MaxAdvertisingPlacement>(StringComparer.Ordinal);

            for (int index = 0; index < definitions.Count; index++)
            {
                AdvertisingPlacementDefinition definition = definitions[index]
                    ?? throw new ArgumentException(
                        $"Advertising placement at index {index} is null.",
                        nameof(definitions));
                MaxAdvertisingPlacement placement = CreatePlacement(definition);

                if (!byId.TryAdd(definition.Id, placement))
                {
                    throw new ArgumentException(
                        $"Duplicate advertising placement id '{definition.Id}'.",
                        nameof(definitions));
                }

                if (placement.AdUnitId.Length == 0)
                {
                    throw new ArgumentException(
                        $"MAX placement '{definition.Id}' has no ad unit ID for the active build platform.",
                        nameof(definitions));
                }

                if (!byAdUnit.TryAdd(placement.AdUnitId, placement))
                {
                    throw new ArgumentException(
                        $"MAX ad unit ID for placement '{definition.Id}' is already used by another placement. " +
                        "MAX callbacks cannot safely disambiguate shared ad unit IDs.",
                        nameof(definitions));
                }

                placements.Add(placement);
            }

            _placements.Clear();
            _placements.AddRange(placements);
            _placementById.Clear();
            _placementByAdUnitId.Clear();
            foreach (MaxAdvertisingPlacement placement in placements)
            {
                _placementById.Add(placement.Definition.Id, placement);
                _placementByAdUnitId.Add(placement.AdUnitId, placement);
            }
        }

        private MaxAdvertisingPlacement CreatePlacement(AdvertisingPlacementDefinition definition)
        {
            if (!_configurationByPlacementId.TryGetValue(
                    definition.Id,
                    out MaxAdvertisingPlacementConfiguration configuration))
            {
                throw new ArgumentException(
                    $"MAX placement '{definition.Id}' has no provider configuration.",
                    "definitions");
            }

            string adUnitId = MaxAdvertisingPlacement.SelectAdUnitId(configuration);
            return new MaxAdvertisingPlacement(definition, adUnitId, configuration.Options);
        }

        private string[] CreateAdUnitIdArray()
        {
            lock (_sync)
            {
                var adUnitIds = new List<string>(_placements.Count);

                for (int index = 0; index < _placements.Count; index++)
                {
                    MaxAdvertisingPlacement placement = _placements[index];

                    if (placement.AdUnitId.Length > 0)
                    {
                        adUnitIds.Add(placement.AdUnitId);
                    }
                }

                return adUnitIds.ToArray();
            }
        }

        private async Task RunSdkInitializationAsync(TaskCompletionSource<bool> owner, string[] adUnitIds)
        {
            try
            {
                _lifetimeToken.ThrowIfCancellationRequested();
                MaxSdkBase.SdkConfiguration configuration =
                    await AppLovinMaxRuntime.InitializeAsync(adUnitIds, _lifetimeToken)
                        .ConfigureAwait(false);

                await UniTask.SwitchToMainThread();
                CompleteInitialization(owner, configuration);
            }
            catch (OperationCanceledException)
                when (_lifetimeToken.IsCancellationRequested)
            {
                // Dispose completes the gateway-owned operation.
            }
            catch (Exception exception)
            {
                await UniTask.SwitchToMainThread();
                FailInitialization(owner, exception);
            }
        }

        private void CompleteInitialization(TaskCompletionSource<bool> owner, MaxSdkBase.SdkConfiguration configuration)
        {
            TaskCompletionSource<bool> completion;
            bool sdkReady;
            string readinessError;

            lock (_sync)
            {
                if (_disposed ||
                    !ReferenceEquals(_sdkInitializationCompletion, owner))
                {
                    return;
                }

                sdkReady =
                    configuration != null &&
                    configuration.IsSuccessfullyInitialized;
                _consentStatus = _ownsAdvertisingConsent
                    ? ResolveConsentStatus(configuration)
                    : AdvertisingConsentStatus.NotRequired;
                _isInitialized = true;
                _canRequestAds = sdkReady &&
                    (!_ownsAdvertisingConsent ||
                     MaxAdvertisingConsentStateResolver.IsResolved(
                         _consentStatus));
                _isDegraded = !_canRequestAds;
                _lastError = CreateReadinessError(sdkReady, _consentStatus);
                readinessError = _lastError;
                completion = _sdkInitializationCompletion;
                completion.TrySetResult(true);
            }

            if (!sdkReady)
            {
                // Initialization still completes (degraded); the failure is reported, not thrown.
                ReportFailure(
                    new AdvertisingFailure(
                        string.Empty,
                        ProviderKey,
                        AdvertisingFailureStage.Initialization,
                        "SdkNotInitialized",
                        readinessError));
            }

            NotifyChanged();
        }

        private void FailInitialization(TaskCompletionSource<bool> owner, Exception exception)
        {
            TaskCompletionSource<bool> completion;

            lock (_sync)
            {
                if (_disposed ||
                    !ReferenceEquals(_sdkInitializationCompletion, owner))
                {
                    return;
                }

                _isInitialized = false;
                _isDegraded = true;
                _canRequestAds = false;
                _lastError = exception?.Message ??
                    "AppLovin MAX SDK initialization failed.";
                completion = _sdkInitializationCompletion;
                _sdkInitializationCompletion = null;
                completion.TrySetException(exception ?? new InvalidOperationException(_lastError));
            }
            ReportFailure(
                new AdvertisingFailure(
                    string.Empty,
                    ProviderKey,
                    AdvertisingFailureStage.Initialization,
                    exception?.GetType().Name,
                    _lastError));
            NotifyChanged();
        }

        private static AdvertisingConsentStatus ResolveConsentStatus(MaxSdkBase.SdkConfiguration configuration)
        {
            return MaxAdvertisingConsentStateResolver.Resolve(
                configuration != null,
                ResolveConsentGeography(configuration),
                configuration != null && MaxSdk.IsUserConsentSet(),
                configuration != null && MaxSdk.CmpService.HasSupportedCmp,
                configuration != null && MaxSdk.HasUserConsent());
        }

        private static MaxAdvertisingConsentGeography
            ResolveConsentGeography(MaxSdkBase.SdkConfiguration configuration)
        {
            if (configuration == null)
            {
                return MaxAdvertisingConsentGeography.Unknown;
            }

            return configuration.ConsentFlowUserGeography ==
                   MaxSdkBase.ConsentFlowUserGeography.Gdpr
                ? MaxAdvertisingConsentGeography.Gdpr
                : configuration.ConsentFlowUserGeography ==
                  MaxSdkBase.ConsentFlowUserGeography.Other
                    ? MaxAdvertisingConsentGeography.Other
                    : MaxAdvertisingConsentGeography.Unknown;
        }

        private void HandleInitializationRecovered()
        {
            DispatchToMainThread(
                () =>
                {
                    bool isInitialized;
                    lock (_sync)
                    {
                        isInitialized = _isInitialized;
                    }

                    if (isInitialized)
                    {
                        RefreshConsentStateMainThread();
                    }
                });
        }

        private void RefreshConsentStateMainThread()
        {
            MaxSdkBase.SdkConfiguration configuration =
                MaxSdk.GetSdkConfiguration();
            bool sdkReady =
                configuration != null &&
                configuration.IsSuccessfullyInitialized;
            AdvertisingConsentStatus status =
                _ownsAdvertisingConsent
                    ? ResolveConsentStatus(configuration)
                    : AdvertisingConsentStatus.NotRequired;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _consentStatus = status;
                _canRequestAds = sdkReady &&
                    (!_ownsAdvertisingConsent ||
                     MaxAdvertisingConsentStateResolver.IsResolved(status));
                _isDegraded = !_canRequestAds;
                _lastError = CreateReadinessError(sdkReady, status);
            }

            NotifyChanged();
        }

        private static string CreateReadinessError(bool sdkReady, AdvertisingConsentStatus consentStatus)
        {
            if (!sdkReady)
            {
                return "AppLovin MAX SDK initialization did not succeed. " +
                       "Check the SDK key and Integration Manager.";
            }

            return MaxAdvertisingConsentStateResolver.IsResolved(consentStatus)
                ? string.Empty
                : "AppLovin MAX consent is unresolved. Complete the " +
                  "central Privacy flow before requesting ads.";
        }
    }
}
