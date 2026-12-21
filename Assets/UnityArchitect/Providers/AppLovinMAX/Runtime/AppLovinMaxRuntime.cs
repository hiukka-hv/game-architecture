using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using static UnityArchitect.Core.Async.TaskCancellation;

namespace UnityArchitect.Platforms.Unity.AppLovinMAX
{
    /// <summary>
    /// Initializes the AppLovin MAX SDK once and shares the result with every caller.
    /// </summary>
    public static class AppLovinMaxRuntime
    {
        private static readonly object Sync = new object();

        private static TaskCompletionSource<MaxSdkBase.SdkConfiguration>
            _initializationCompletion;
        private static bool _initializationCallbackSubscribed;

        /// <summary>
        /// Raised when MAX reports success after its first callback reported a failure, for example an offline launch
        /// that got its connection later. <see cref="InitializeAsync"/> already returned the failed configuration.
        /// </summary>
        public static event Action InitializationRecovered;

        // Test seams: default to the real SDK.
        internal static Func<bool> IsSdkInitialized = MaxSdk.IsInitialized;
        internal static Func<MaxSdkBase.SdkConfiguration> GetSdkConfiguration = MaxSdk.GetSdkConfiguration;
        internal static Action<string[]> StartSdkInitialization = MaxSdk.InitializeSdk;

        public static async Task<MaxSdkBase.SdkConfiguration>
            InitializeAsync(IReadOnlyList<string> adUnitIds = null, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await UniTask.SwitchToMainThread(cancellationToken);

            Task<MaxSdkBase.SdkConfiguration> operation;
            bool owner = false;

            lock (Sync)
            {
                if (IsSdkInitialized())
                {
                    return GetSdkConfiguration();
                }

                if (_initializationCompletion == null)
                {
                    _initializationCompletion =
                        new TaskCompletionSource<
                            MaxSdkBase.SdkConfiguration>(TaskCreationOptions.RunContinuationsAsynchronously);
                    owner = true;
                }

                operation = _initializationCompletion.Task;
            }

            if (owner)
            {
                BeginInitialization(CopyAdUnitIds(adUnitIds));
            }

            return await WaitForCallerAsync(operation, cancellationToken)
                .ConfigureAwait(false);
        }

        private static void BeginInitialization(string[] adUnitIds)
        {
            try
            {
                SubscribeInitializationCallback();
                StartSdkInitialization(adUnitIds);
            }
            catch (Exception exception)
            {
                FailInitialization(exception);
            }
        }

        private static void SubscribeInitializationCallback()
        {
            lock (Sync)
            {
                if (_initializationCallbackSubscribed)
                {
                    return;
                }

                MaxSdkCallbacks.OnSdkInitializedEvent +=
                    HandleSdkInitialized;
                _initializationCallbackSubscribed = true;
            }
        }

        private static void UnsubscribeInitializationCallbackLocked()
        {
            if (!_initializationCallbackSubscribed)
            {
                return;
            }

            MaxSdkCallbacks.OnSdkInitializedEvent -= HandleSdkInitialized;
            _initializationCallbackSubscribed = false;
        }

        internal static void HandleSdkInitialized(MaxSdkBase.SdkConfiguration configuration)
        {
            TaskCompletionSource<MaxSdkBase.SdkConfiguration> completion;
            bool succeeded = configuration != null && configuration.IsSuccessfullyInitialized;

            lock (Sync)
            {
                completion = _initializationCompletion;

                // A failed first result keeps listening: MAX may still succeed later.
                if (succeeded)
                {
                    UnsubscribeInitializationCallbackLocked();
                }
            }

            bool isFirstResult = completion == null || completion.TrySetResult(configuration);
            if (succeeded && !isFirstResult)
            {
                InitializationRecovered?.Invoke();
            }
        }

        private static void FailInitialization(Exception exception)
        {
            TaskCompletionSource<MaxSdkBase.SdkConfiguration> completion;

            lock (Sync)
            {
                completion = _initializationCompletion;
                _initializationCompletion = null;
                UnsubscribeInitializationCallbackLocked();
            }

            completion?.TrySetException(
                exception ?? new InvalidOperationException(
                    "AppLovin MAX SDK initialization failed."));
        }

        internal static void ResetForTests()
        {
            lock (Sync)
            {
                _initializationCompletion = null;
                UnsubscribeInitializationCallbackLocked();
            }

            InitializationRecovered = null;
            IsSdkInitialized = MaxSdk.IsInitialized;
            GetSdkConfiguration = MaxSdk.GetSdkConfiguration;
            StartSdkInitialization = MaxSdk.InitializeSdk;
        }

        private static string[] CopyAdUnitIds(IReadOnlyList<string> adUnitIds)
        {
            if (adUnitIds == null || adUnitIds.Count == 0)
            {
                return null;
            }

            var copy = new string[adUnitIds.Count];

            for (int index = 0; index < adUnitIds.Count; index++)
            {
                copy[index] = adUnitIds[index];
            }

            return copy;
        }
    }
}
