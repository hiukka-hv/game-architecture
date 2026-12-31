using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityArchitect.Systems.Analytics;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Adjust
{
    internal sealed class AdjustTrackingPermission : ITrackingPermission
    {
        private readonly Action<Action<int>> _request;
        private readonly TimeSpan _timeout;
        private readonly Func<bool> _isFocused;

        public AdjustTrackingPermission(Action<Action<int>> request, TimeSpan timeout, Func<bool> isFocused = null)
        {
            _request = request ?? throw new ArgumentNullException(nameof(request));
            _timeout = timeout;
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
                    await UniTask.Yield(PlayerLoopTiming.Update, limit.Token);
                }

                var answer = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
                using (limit.Token.Register(() => answer.TrySetCanceled()))
                {
                    _request(status => answer.TrySetResult(status));
                    Debug.Log($"[Adjust] Tracking permission status: {await answer.Task}.");
                }
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                Debug.LogWarning($"[Adjust] No answer to the tracking permission within {_timeout.TotalSeconds:0} " +
                    "seconds; analytics and ads start without it.");
            }
        }
    }
}
