using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.AppLovinMAX;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    internal sealed class MaxAdvertisingConsentService :
        IAdvertisingConsentService
    {
        private readonly object _sync = new object();
        private readonly SemaphoreSlim _operationGate = new SemaphoreSlim(1, 1);

        private AdvertisingConsentSnapshot _current =
            new AdvertisingConsentSnapshot(
                false,
                false,
                AdvertisingConsentStatus.Unknown);
        private bool _disposed;

        public AdvertisingConsentSnapshot Current
        {
            get
            {
                lock (_sync)
                {
                    return _current;
                }
            }
        }

        public event Action<AdvertisingConsentSnapshot> Changed;

        public Task InitializeAsync(CancellationToken cancellationToken = default)
        {
            return RunExclusiveAsync(InitializeCoreAsync, cancellationToken);
        }

        private async Task InitializeCoreAsync(CancellationToken cancellationToken)
        {
            ThrowIfDisposed();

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
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfDisposed();
            Publish(CreateSnapshot(configuration));
        }

        public Task RefreshAsync(CancellationToken cancellationToken = default)
        {
            return RunExclusiveAsync(RefreshCoreAsync, cancellationToken);
        }

        private async Task RefreshCoreAsync(CancellationToken cancellationToken)
        {
            ThrowIfDisposed();
            RequireInitialized();
            cancellationToken.ThrowIfCancellationRequested();
            await UniTask.SwitchToMainThread(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfDisposed();
            Publish(CreateSnapshot(MaxSdk.GetSdkConfiguration()));
        }

        public Task ShowPrivacyOptionsAsync(CancellationToken cancellationToken = default)
        {
            return RunExclusiveAsync(ShowPrivacyOptionsCoreAsync, cancellationToken);
        }

        private async Task ShowPrivacyOptionsCoreAsync(CancellationToken cancellationToken)
        {
            ThrowIfDisposed();
            RequireInitialized();
            cancellationToken.ThrowIfCancellationRequested();
            await UniTask.SwitchToMainThread(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfDisposed();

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
                    "enable MAX Terms and Privacy Policy Flow.");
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
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfDisposed();
            Publish(CreateSnapshot(MaxSdk.GetSdkConfiguration()));
        }

        private async Task RunExclusiveAsync(Func<CancellationToken, Task> operation, CancellationToken cancellationToken)
        {
            ThrowIfDisposed();
            await _operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                ThrowIfDisposed();
                cancellationToken.ThrowIfCancellationRequested();
                await operation(cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _operationGate.Release();
            }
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

        private static AdvertisingConsentSnapshot CreateSnapshot(
            MaxSdkBase.SdkConfiguration configuration)
        {
            bool sdkReady =
                configuration != null &&
                configuration.IsSuccessfullyInitialized;
            AdvertisingConsentStatus status =
                MaxAdvertisingConsentStateResolver.Resolve(
                    configuration != null,
                    ResolveGeography(configuration),
                    configuration != null && MaxSdk.IsUserConsentSet(),
                    configuration != null &&
                    MaxSdk.CmpService.HasSupportedCmp,
                    configuration != null && MaxSdk.HasUserConsent());
            bool degraded =
                !sdkReady ||
                !MaxAdvertisingConsentStateResolver.IsResolved(status);
            string error = sdkReady
                ? degraded
                    ? "MAX could not resolve advertising consent."
                    : string.Empty
                : "AppLovin MAX SDK initialization did not succeed. " +
                  "Check the SDK key and Integration Manager.";

            return new AdvertisingConsentSnapshot(
                true,
                degraded,
                status,
                error);
        }

        private static MaxAdvertisingConsentGeography ResolveGeography(
            MaxSdkBase.SdkConfiguration configuration)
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

        private void Publish(AdvertisingConsentSnapshot snapshot)
        {
            Action<AdvertisingConsentSnapshot> handlers;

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
                lock (_sync)
                {
                    if (_disposed)
                    {
                        return;
                    }
                }

                try
                {
                    ((Action<AdvertisingConsentSnapshot>)
                        invocationList[index]).Invoke(snapshot);
                }
                catch
                {
                    // Observers cannot corrupt consent ownership.
                }
            }
        }

        private void RequireInitialized()
        {
            lock (_sync)
            {
                if (!_current.IsInitialized)
                {
                    throw new InvalidOperationException(
                        "MAX advertising consent is not initialized.");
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
                        nameof(MaxAdvertisingConsentService));
                }
            }
        }
    }
}
