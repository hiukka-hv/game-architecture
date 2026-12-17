using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Game.Rewards
{
    /// <summary>
    /// Plays a held reward without making the caller wait, so the screen stays usable while it flies. Cancelling
    /// stops the animation and a failure is logged; either way the counters end on the saved balance. Main thread.
    /// </summary>
    internal static class RewardFlight
    {
        public static void Start(IRewardPresentationService presentation, RewardPresentationRequest request,
            CancellationToken cancellationToken)
        {
            PlayAsync(presentation, request, cancellationToken).Forget();
        }

        private static async UniTaskVoid PlayAsync(IRewardPresentationService presentation,
            RewardPresentationRequest request, CancellationToken cancellationToken)
        {
            try
            {
                await presentation.PresentAsync(request, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                request.Reservation?.Dispose();
            }
            catch (Exception exception)
            {
                request.Reservation?.Dispose();
                Debug.LogException(exception);
            }
        }
    }
}
