using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    internal sealed partial class MaxAdvertisingGateway
    {
        private readonly struct MaxAdvertisingRetryDecision
        {
            public static readonly MaxAdvertisingRetryDecision None =
                new MaxAdvertisingRetryDecision(false, 0, 0d);

            public bool Scheduled { get; }
            public int Attempt { get; }
            public double DelaySeconds { get; }

            public MaxAdvertisingRetryDecision(
                bool scheduled,
                int attempt,
                double delaySeconds)
            {
                Scheduled = scheduled;
                Attempt = attempt;
                DelaySeconds = delaySeconds;
            }
        }

        private MaxAdvertisingRetryDecision ScheduleRetry(
            MaxAdvertisingPlacement placement)
        {
            int generation;
            int attempt;
            double delaySeconds;
            CancellationToken lifetimeToken;

            lock (_sync)
            {
                if (!CanLoadLocked(placement) ||
                    placement.Options.MaximumRetryAttempts == 0 ||
                    placement.RetryAttempt >=
                    placement.Options.MaximumRetryAttempts ||
                    (placement.Definition.IsDisplay && placement.IsVisible))
                {
                    return MaxAdvertisingRetryDecision.None;
                }

                placement.RetryAttempt++;
                attempt = placement.RetryAttempt;
                generation = ++placement.RetryGeneration;
                delaySeconds = Math.Min(
                    Math.Pow(2d, attempt - 1),
                    placement.Options.MaximumRetryDelaySeconds);
                lifetimeToken = _lifetimeToken;
            }

            RetryAfterDelayAsync(
                    placement,
                    generation,
                    delaySeconds,
                    lifetimeToken)
                .Forget();

            return new MaxAdvertisingRetryDecision(
                true,
                attempt,
                delaySeconds);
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
                    if (!CanLoadLocked(placement) ||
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
