using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;

namespace UnityArchitect.Platforms.Unity.AppLovinMAX
{
    public static class AppLovinMaxRuntime
    {
        private static readonly object Sync = new object();

        private static TaskCompletionSource<MaxSdkBase.SdkConfiguration>
            _initializationCompletion;
        private static bool _initializationCallbackSubscribed;

        public static async Task<MaxSdkBase.SdkConfiguration>
            InitializeAsync(
                IReadOnlyList<string> adUnitIds = null,
                CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await UniTask.SwitchToMainThread(cancellationToken);

            Task<MaxSdkBase.SdkConfiguration> operation;
            bool owner = false;

            lock (Sync)
            {
                if (MaxSdk.IsInitialized())
                {
                    return MaxSdk.GetSdkConfiguration();
                }

                if (_initializationCompletion == null)
                {
                    _initializationCompletion =
                        new TaskCompletionSource<
                            MaxSdkBase.SdkConfiguration>(
                            TaskCreationOptions.RunContinuationsAsynchronously);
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
                MaxSdk.InitializeSdk(adUnitIds);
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

        private static void HandleSdkInitialized(
            MaxSdkBase.SdkConfiguration configuration)
        {
            TaskCompletionSource<MaxSdkBase.SdkConfiguration> completion;

            lock (Sync)
            {
                completion = _initializationCompletion;
                UnsubscribeInitializationCallbackLocked();
            }

            completion?.TrySetResult(configuration);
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

        private static string[] CopyAdUnitIds(
            IReadOnlyList<string> adUnitIds)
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

        internal static async Task<T> WaitForCallerAsync<T>(
            Task<T> operation,
            CancellationToken cancellationToken)
        {
            if (!cancellationToken.CanBeCanceled || operation.IsCompleted)
            {
                return await operation.ConfigureAwait(false);
            }

            var cancellation = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);

            using (cancellationToken.Register(
                       state =>
                           ((TaskCompletionSource<bool>)state)
                           .TrySetResult(true),
                       cancellation))
            {
                if (operation != await Task.WhenAny(
                            operation,
                            cancellation.Task)
                        .ConfigureAwait(false))
                {
                    throw new OperationCanceledException(cancellationToken);
                }
            }

            return await operation.ConfigureAwait(false);
        }
    }
}
