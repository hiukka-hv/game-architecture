using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.AppLovinMAX;
using UnityArchitect.Systems.Privacy;

namespace UnityArchitect.Platforms.Unity.Privacy.AppLovinMAX
{
    internal sealed class AppLovinMaxPrivacyConsentProvider :
        IPrivacyConsentProvider
    {
        private readonly object _sync = new object();
        private readonly string _purposeId;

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

        public AppLovinMaxPrivacyConsentProvider(string purposeId)
        {
            _purposeId = PrivacyPurposeId.Require(
                purposeId,
                nameof(purposeId));
        }

        public async Task InitializeAsync(
            IReadOnlyList<PrivacyConsentDefinition> purposes,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ValidatePurposes(purposes);

            lock (_sync)
            {
                if (_current.IsInitialized)
                {
                    return;
                }
            }

            MaxSdkBase.SdkConfiguration configuration =
                await AppLovinMaxRuntime.InitializeAsync(
                        cancellationToken: cancellationToken)
                    .ConfigureAwait(false);

            await UniTask.SwitchToMainThread(cancellationToken);
            Publish(CreateSnapshot(configuration));
        }

        public async Task RefreshAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            RequireInitialized();
            cancellationToken.ThrowIfCancellationRequested();
            await UniTask.SwitchToMainThread(cancellationToken);
            Publish(CreateSnapshot(MaxSdk.GetSdkConfiguration()));
        }

        public Task RequestConsentAsync(
            CancellationToken cancellationToken = default)
        {
            return ShowPrivacyOptionsAsync(cancellationToken);
        }

        public async Task ShowPrivacyOptionsAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            RequireInitialized();
            cancellationToken.ThrowIfCancellationRequested();
            await UniTask.SwitchToMainThread(cancellationToken);

            MaxSdkBase.SdkConfiguration configuration =
                MaxSdk.GetSdkConfiguration();

            if (configuration != null &&
                configuration.ConsentFlowUserGeography ==
                MaxSdkBase.ConsentFlowUserGeography.Other)
            {
                Publish(CreateSnapshot(configuration));
                return;
            }

            if (!MaxSdk.CmpService.HasSupportedCmp)
            {
                throw new InvalidOperationException(
                    "No supported AppLovin MAX CMP is available. " +
                    "Configure and publish the Google UMP message and " +
                    "enable the MAX Terms and Privacy Policy Flow.");
            }

            MaxCmpError error =
                await AppLovinMaxCmpCoordinator
                    .ShowForExistingUserAsync(cancellationToken)
                    .ConfigureAwait(false);

            if (error != null &&
                error.Code != MaxCmpError.ErrorCode.FormNotRequired)
            {
                throw new InvalidOperationException(
                    string.IsNullOrWhiteSpace(error.Message)
                        ? "AppLovin MAX consent form failed."
                        : error.Message);
            }

            await UniTask.SwitchToMainThread(cancellationToken);
            Publish(CreateSnapshot(MaxSdk.GetSdkConfiguration()));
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
                Changed = null;
            }
        }

        private PrivacyConsentProviderSnapshot CreateSnapshot(
            MaxSdkBase.SdkConfiguration configuration)
        {
            PrivacyConsentStatus status = ResolveStatus(configuration);
            bool sdkReady =
                configuration != null &&
                configuration.IsSuccessfullyInitialized;
            bool degraded =
                !sdkReady || status == PrivacyConsentStatus.Unknown;
            string error = sdkReady
                ? status == PrivacyConsentStatus.Unknown
                    ? "MAX could not determine the applicable consent state."
                    : string.Empty
                : "AppLovin MAX SDK initialization did not succeed. " +
                  "Check the SDK key and Integration Manager.";

            return new PrivacyConsentProviderSnapshot(
                true,
                degraded,
                new[]
                {
                    new PrivacyConsentRecord(
                        _purposeId,
                        status,
                        DateTimeOffset.UtcNow)
                },
                error);
        }

        private static PrivacyConsentStatus ResolveStatus(
            MaxSdkBase.SdkConfiguration configuration)
        {
            if (configuration == null)
            {
                return PrivacyConsentStatus.Unknown;
            }

            if (configuration.ConsentFlowUserGeography ==
                MaxSdkBase.ConsentFlowUserGeography.Other)
            {
                return PrivacyConsentStatus.NotRequired;
            }

            if (!MaxSdk.IsUserConsentSet())
            {
                return PrivacyConsentStatus.Unknown;
            }

            return MaxSdk.HasUserConsent()
                ? PrivacyConsentStatus.Granted
                : PrivacyConsentStatus.Denied;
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
                    // Observers cannot corrupt provider ownership.
                }
            }
        }

        private void ValidatePurposes(
            IReadOnlyList<PrivacyConsentDefinition> purposes)
        {
            if (purposes == null || purposes.Count != 1 ||
                purposes[0] == null ||
                !string.Equals(
                    purposes[0].Id,
                    _purposeId,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"AppLovin MAX Privacy provider supports only " +
                    $"purpose '{_purposeId}'.");
            }
        }

        private void RequireInitialized()
        {
            lock (_sync)
            {
                if (!_current.IsInitialized)
                {
                    throw new InvalidOperationException(
                        "AppLovin MAX Privacy provider is not initialized.");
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
                        nameof(AppLovinMaxPrivacyConsentProvider));
                }
            }
        }
    }
}
