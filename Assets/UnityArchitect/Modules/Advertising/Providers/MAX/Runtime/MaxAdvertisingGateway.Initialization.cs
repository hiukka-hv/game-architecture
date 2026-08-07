using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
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

            lock (_sync)
            {
                if (_isInitialized)
                {
                    return;
                }

                if (_sdkInitializationCompletion == null)
                {
                    ConfigurePlacementsLocked(placements);
                    owner = new TaskCompletionSource<bool>(
                        TaskCreationOptions.RunContinuationsAsynchronously);
                    _sdkInitializationCompletion = owner;
                    _lastError = string.Empty;
                }

                initialization = _sdkInitializationCompletion.Task;
            }

            if (owner != null)
            {
                _ = RunSdkInitializationAsync(
                    owner,
                    CreateAdUnitIdArray());
            }

            await WaitForCallerAsync(initialization, cancellationToken)
                .ConfigureAwait(false);
        }

        private void ConfigurePlacementsLocked(
            IReadOnlyList<AdvertisingPlacementDefinition> definitions)
        {
            if (definitions == null)
            {
                throw new ArgumentNullException(nameof(definitions));
            }

            _placements.Clear();
            _placementById.Clear();
            _placementByAdUnitId.Clear();

            for (int index = 0; index < definitions.Count; index++)
            {
                AdvertisingPlacementDefinition definition = definitions[index]
                    ?? throw new ArgumentException(
                        $"Advertising placement at index {index} is null.",
                        nameof(definitions));
                string adUnitId = MaxAdvertisingPlacement.SelectAdUnitId(
                    definition);
                var placement = new MaxAdvertisingPlacement(
                    definition,
                    adUnitId);

                if (!_placementById.TryAdd(definition.Id, placement))
                {
                    throw new ArgumentException(
                        $"Duplicate advertising placement id " +
                        $"'{definition.Id}'.",
                        nameof(definitions));
                }

                if (definition.Enabled && adUnitId.Length == 0)
                {
                    throw new ArgumentException(
                        $"MAX placement '{definition.Id}' has no ad unit ID " +
                        "for the active build platform.",
                        nameof(definitions));
                }

                if (adUnitId.Length > 0 &&
                    !_placementByAdUnitId.TryAdd(adUnitId, placement))
                {
                    throw new ArgumentException(
                        $"MAX ad unit ID for placement '{definition.Id}' is " +
                        "already used by another placement. MAX callbacks " +
                        "cannot safely disambiguate shared ad unit IDs.",
                        nameof(definitions));
                }

                _placements.Add(placement);
            }
        }

        private string[] CreateAdUnitIdArray()
        {
            lock (_sync)
            {
                var adUnitIds = new List<string>(_placements.Count);

                for (int index = 0; index < _placements.Count; index++)
                {
                    MaxAdvertisingPlacement placement = _placements[index];

                    if (placement.Definition.Enabled &&
                        placement.AdUnitId.Length > 0)
                    {
                        adUnitIds.Add(placement.AdUnitId);
                    }
                }

                return adUnitIds.ToArray();
            }
        }

        private async Task RunSdkInitializationAsync(
            TaskCompletionSource<bool> owner,
            string[] adUnitIds)
        {
            try
            {
                MaxSdkBase.SdkConfiguration configuration =
                    await AppLovinMaxRuntime.InitializeAsync(
                            adUnitIds,
                            _lifetime.Token)
                        .ConfigureAwait(false);

                await UniTask.SwitchToMainThread();
                CompleteInitialization(owner, configuration);
            }
            catch (OperationCanceledException)
                when (_lifetime.IsCancellationRequested)
            {
                // Dispose completes the gateway-owned operation.
            }
            catch (Exception exception)
            {
                await UniTask.SwitchToMainThread();
                FailInitialization(owner, exception);
            }
        }

        private void CompleteInitialization(
            TaskCompletionSource<bool> owner,
            MaxSdkBase.SdkConfiguration configuration)
        {
            TaskCompletionSource<bool> completion;

            lock (_sync)
            {
                if (_disposed ||
                    !ReferenceEquals(_sdkInitializationCompletion, owner))
                {
                    return;
                }

                _isInitialized = true;
                _canRequestAds =
                    configuration != null &&
                    configuration.IsSuccessfullyInitialized;
                _isDegraded = !_canRequestAds;
                _consentStatus = ResolveConsentStatus(configuration);
                _lastError = _canRequestAds
                    ? string.Empty
                    : "AppLovin MAX SDK initialization did not succeed. " +
                      "Check the SDK key and Integration Manager.";
                completion = _sdkInitializationCompletion;
            }

            completion.TrySetResult(true);
            NotifyChanged();
        }

        private void FailInitialization(
            TaskCompletionSource<bool> owner,
            Exception exception)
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
            }

            completion.TrySetException(
                exception ?? new InvalidOperationException(_lastError));
            NotifyChanged();
        }

        private static AdvertisingConsentStatus ResolveConsentStatus(
            MaxSdkBase.SdkConfiguration configuration)
        {
            if (configuration == null)
            {
                return AdvertisingConsentStatus.Unavailable;
            }

            if (configuration.ConsentFlowUserGeography ==
                MaxSdkBase.ConsentFlowUserGeography.Other)
            {
                return AdvertisingConsentStatus.NotRequired;
            }

            bool isSet = MaxSdk.IsUserConsentSet();

            if (!isSet)
            {
                return configuration.ConsentFlowUserGeography ==
                       MaxSdkBase.ConsentFlowUserGeography.Gdpr
                    ? AdvertisingConsentStatus.Required
                    : AdvertisingConsentStatus.Unknown;
            }

            return MaxSdk.HasUserConsent()
                ? AdvertisingConsentStatus.Obtained
                : AdvertisingConsentStatus.Denied;
        }
    }
}
