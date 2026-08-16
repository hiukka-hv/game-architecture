using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using GoogleMobileAds.Ump.Api;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.AdMob
{
    internal sealed class GoogleUmpAdvertisingConsentService :
        IAdvertisingConsentService
    {
        private readonly object _sync = new object();
        private readonly bool _tagForUnderAgeOfConsent;
        private readonly GoogleUmpDebugGeography _debugGeography;
        private readonly string[] _testDeviceHashedIds;
        private readonly AdMobUnityMainThread _mainThread;

        private AdvertisingConsentSnapshot _current =
            new AdvertisingConsentSnapshot(
                false,
                false,
                AdvertisingConsentStatus.Unknown);
        private bool _disposed;

        public GoogleUmpAdvertisingConsentService(
            bool tagForUnderAgeOfConsent,
            GoogleUmpDebugGeography debugGeography,
            string[] testDeviceHashedIds)
        {
            _tagForUnderAgeOfConsent = tagForUnderAgeOfConsent;
            _debugGeography = debugGeography;
            _testDeviceHashedIds = testDeviceHashedIds ??
                                   Array.Empty<string>();
            _mainThread = new AdMobUnityMainThread();
        }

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

        public async Task InitializeAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            lock (_sync)
            {
                if (_current.IsInitialized)
                {
                    return;
                }
            }

            await UpdateAndShowIfRequiredAsync(cancellationToken);
        }

        public Task RefreshAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            RequireInitialized();
            return UpdateAndShowIfRequiredAsync(cancellationToken);
        }

        public async Task ShowPrivacyOptionsAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            RequireInitialized();
            cancellationToken.ThrowIfCancellationRequested();

            bool required = await _mainThread.RunAsync(
                () => ConsentInformation.PrivacyOptionsRequirementStatus ==
                      PrivacyOptionsRequirementStatus.Required,
                cancellationToken);
            if (!required)
            {
                AdvertisingConsentSnapshot current =
                    await _mainThread.RunAsync(
                        CreateSnapshot,
                        cancellationToken);
                Publish(current);
                return;
            }

            await WaitForFormAsync(
                callback => ConsentForm.ShowPrivacyOptionsForm(callback),
                cancellationToken);
            AdvertisingConsentSnapshot snapshot =
                await _mainThread.RunAsync(
                    CreateSnapshot,
                    cancellationToken);
            Publish(snapshot);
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

        private async Task UpdateAndShowIfRequiredAsync(
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var request = new ConsentRequestParameters
            {
                TagForUnderAgeOfConsent = _tagForUnderAgeOfConsent,
                ConsentDebugSettings = new ConsentDebugSettings
                {
                    DebugGeography = (DebugGeography)_debugGeography,
                    TestDeviceHashedIds =
                        new List<string>(_testDeviceHashedIds)
                }
            };

            await WaitForFormAsync(
                callback => ConsentInformation.Update(request, callback),
                cancellationToken);
            await WaitForFormAsync(
                callback =>
                    ConsentForm.LoadAndShowConsentFormIfRequired(callback),
                cancellationToken);
            AdvertisingConsentSnapshot snapshot =
                await _mainThread.RunAsync(
                    CreateSnapshot,
                    cancellationToken);
            Publish(snapshot);
        }

        private static AdvertisingConsentSnapshot CreateSnapshot()
        {
            ConsentStatus consentStatus = ConsentInformation.ConsentStatus;
            bool canRequestAds = ConsentInformation.CanRequestAds();
            AdvertisingConsentStatus status =
                GoogleUmpAdvertisingConsentStateResolver.Resolve(
                    consentStatus,
                    canRequestAds);
            bool degraded =
                !GoogleUmpAdvertisingConsentStateResolver.IsResolved(status);
            return new AdvertisingConsentSnapshot(
                true,
                degraded,
                status,
                degraded
                    ? "Google UMP consent is unresolved; ads cannot be " +
                      "requested yet."
                    : string.Empty);
        }

        private async Task WaitForFormAsync(
            Action<Action<FormError>> start,
            CancellationToken cancellationToken)
        {
            var completion = new TaskCompletionSource<FormError>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            using (cancellationToken.Register(
                       () => completion.TrySetCanceled(cancellationToken)))
            {
                await _mainThread.RunAsync(
                    () => start(
                        error => completion.TrySetResult(error)),
                    cancellationToken);
                FormError error = await completion.Task;

                if (error != null)
                {
                    throw new InvalidOperationException(
                        string.IsNullOrWhiteSpace(error.Message)
                            ? "Google UMP consent operation failed."
                            : error.Message);
                }
            }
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
                        "Google UMP advertising consent is not initialized.");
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
                        nameof(GoogleUmpAdvertisingConsentService));
                }
            }
        }
    }
}
