using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Privacy;
using UnityEngine;
#if UNITY_IOS
using Unity.Advertisement.IosSupport;
#endif

namespace UnityArchitect.Platforms.Unity.Privacy
{
    internal sealed class IosTrackingPermission : ITrackingPermission
    {
        private readonly Action<Action<int>> _request;
        private readonly TimeSpan _timeout;
        private readonly Func<bool> _isFocused;

        public IosTrackingPermission(TimeSpan timeout, Action<Action<int>> request = null, Func<bool> isFocused = null)
        {
            _timeout = timeout;
            _request = request ?? RequestFromSystem;
            _isFocused = isFocused ?? (() => Application.isFocused);
        }

        public async Task RequestAsync(CancellationToken cancellationToken = default)
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limit.CancelAfter(_timeout);
            try
            {
                // iOS shows no ATT prompt while the app is inactive, such as under another system prompt.
                while (!_isFocused())
                {
                    await Task.Yield();
                    limit.Token.ThrowIfCancellationRequested();
                }

                var answer = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
                using (limit.Token.Register(() => answer.TrySetCanceled()))
                {
                    _request(status => answer.TrySetResult(status));
                    Debug.Log($"[Privacy] iOS tracking permission status: {await answer.Task}.");
                }
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                Debug.LogWarning($"[Privacy] No answer to the iOS tracking permission within " +
                    $"{_timeout.TotalSeconds:0} seconds; analytics and ads start without it.");
            }
        }

        private static void RequestFromSystem(Action<int> answered)
        {
#if UNITY_IOS
            ATTrackingStatusBinding.RequestAuthorizationTracking(status => answered(status));
#else
            answered(0);
#endif
        }
    }
}
