using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    internal sealed partial class MaxAdvertisingGateway
    {
        private void ScheduleRetry(MaxAdvertisingPlacement placement)
        {
            int generation;
            double delaySeconds;
            CancellationToken lifetimeToken;

            lock (_sync)
            {
                if (_disposed ||
                    placement.Options.MaximumRetryAttempts == 0 ||
                    placement.RetryAttempt >=
                    placement.Options.MaximumRetryAttempts ||
                    (placement.Definition.IsBanner && placement.IsVisible))
                {
                    return;
                }

                placement.RetryAttempt++;
                generation = ++placement.RetryGeneration;
                delaySeconds = Math.Min(
                    Math.Pow(2d, placement.RetryAttempt - 1),
                    placement.Options.MaximumRetryDelaySeconds);
                lifetimeToken = _lifetime.Token;
            }

            RetryAfterDelayAsync(
                    placement,
                    generation,
                    delaySeconds,
                    lifetimeToken)
                .Forget();
        }

        private async UniTask RetryAfterDelayAsync(
            MaxAdvertisingPlacement placement,
            int generation,
            double delaySeconds,
            CancellationToken lifetimeToken)
        {
            try
            {
                await UniTask.Delay(
                    TimeSpan.FromSeconds(delaySeconds),
                    DelayType.Realtime,
                    PlayerLoopTiming.Update,
                    lifetimeToken);
                await UniTask.SwitchToMainThread(lifetimeToken);

                lock (_sync)
                {
                    if (_disposed ||
                        placement.RetryGeneration != generation ||
                        placement.Availability !=
                        AdvertisingAvailability.Unavailable)
                    {
                        return;
                    }
                }

                BeginLoadMainThread(placement, false);
            }
            catch (OperationCanceledException)
            {
                // Gateway shutdown owns retry cancellation.
            }
            catch (Exception exception)
            {
                HandleLoadStartFailure(placement, exception);
            }
        }
    }
}
