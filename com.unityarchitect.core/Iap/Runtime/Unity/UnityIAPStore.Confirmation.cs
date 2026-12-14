using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine.Purchasing;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.IAP
{
    internal sealed partial class UnityIAPStore : IIAPStore
    {
        public async Task ConfirmAsync(string orderToken, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(orderToken))
            {
                throw new ArgumentException("Unity IAP order token cannot be empty.", nameof(orderToken));
            }

            cancellationToken.ThrowIfCancellationRequested();
            PendingOrder pending;
            TaskCompletionSource<bool> completion;
            bool startConfirmation = false;

            lock (_sync)
            {
                ThrowIfDisposed();

                if (_confirmedUnityOrders.ContainsKey(orderToken) && !_pendingUnityOrders.ContainsKey(orderToken))
                {
                    return;
                }

#if UNITY_EDITOR
                if (_pendingEditorOrders.TryGetValue(orderToken, out IAPPurchaseOrder editorOrder))
                {
                    _pendingEditorOrders.Remove(orderToken);
                    _confirmedUnityOrders[orderToken] = IAPOrderIdentity.Capture(editorOrder);
                    return;
                }
#endif

                if (!_pendingUnityOrders.TryGetValue(orderToken, out var accepted))
                {
                    throw new InvalidOperationException($"Unity IAP pending order '{orderToken}' is no longer available.");
                }

                pending = accepted.Native;
                if (!_confirmationWaiters.TryGetValue(orderToken, out completion))
                {
                    completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _confirmationWaiters.Add(orderToken, completion);
                    startConfirmation = true;
                }
            }

            if (startConfirmation)
            {
                _ = DispatchConfirmationAsync(orderToken, pending, completion);
            }

            await WaitForCallbackAsync(completion.Task, cancellationToken, $"confirm order '{orderToken}'").ConfigureAwait(false);
        }

        private async Task DispatchConfirmationAsync(string orderToken, PendingOrder pending, TaskCompletionSource<bool> completion)
        {
            try
            {
                await _dispatcher.InvokeAsync(() =>
                {
                    ThrowIfDisposed();
                    _controller.ConfirmPurchase(pending);
                }, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                lock (_sync)
                {
                    if (_confirmationWaiters.TryGetValue(orderToken, out TaskCompletionSource<bool> active) &&
                        ReferenceEquals(active, completion))
                    {
                        _confirmationWaiters.Remove(orderToken);
                        completion.TrySetException(exception);
                        _ = completion.Task.Exception;
                    }
                }
            }
        }
    }
}
