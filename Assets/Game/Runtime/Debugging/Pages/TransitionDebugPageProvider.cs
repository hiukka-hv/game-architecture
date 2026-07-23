using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Platforms.Unity.Transition;

namespace Game.Debugging
{
    internal sealed class TransitionDebugPageProvider :
        IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;
        private readonly TransitionConfig _config;
        private string _lastProbe = "Not executed";

        public string Id => "transition";
        public string DisplayName => "Transition";
        public int Order => 9;

        public TransitionDebugPageProvider(
            IServiceProvider services,
            TransitionConfig config)
        {
            _services = new DebugServiceAccessor(services);
            _config = config
                ?? throw new ArgumentNullException(nameof(config));
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("State")
                .Value(
                    "Alpha",
                    () => Transition().Alpha.ToString("0.000"))
                .Value(
                    "Covered",
                    () => Transition().IsCovered.ToString())
                .Value(
                    "Transitioning",
                    () => Transition().IsTransitioning.ToString())
                .Value(
                    "Pending Operations",
                    () => Transition().PendingCount.ToString())
                .Header("Configuration")
                .Value(
                    "Start Covered",
                    () => _config.StartCovered.ToString())
                .Value(
                    "Cover Duration",
                    () => $"{_config.CoverDuration:0.###}s")
                .Value(
                    "Reveal Duration",
                    () => $"{_config.RevealDuration:0.###}s")
                .Header("Safe Probes")
                .Value("Last Probe", () => _lastProbe)
                .Button("Run Fade Cycle", RunFadeCycleAsync)
                .Button(
                    "Verify Cancellation Rollback",
                    RunCancellationProbeAsync)
                .Build();
        }

        private async Task RunFadeCycleAsync(
            CancellationToken cancellationToken)
        {
            ITransitionService transition = Transition();
            EnsureIdle(transition);

            bool restoreCovered = transition.IsCovered;
            _lastProbe = "Fade cycle running";

            try
            {
                if (restoreCovered)
                {
                    await transition.RevealAsync(
                        _config.RevealDuration,
                        cancellationToken);
                    await transition.CoverAsync(
                        _config.CoverDuration,
                        cancellationToken);
                }
                else
                {
                    await transition.CoverAsync(
                        _config.CoverDuration,
                        cancellationToken);
                    await transition.RevealAsync(
                        _config.RevealDuration,
                        cancellationToken);
                }

                _lastProbe = "Passed · state restored";
            }
            finally
            {
                RestoreImmediate(transition, restoreCovered);
            }
        }

        private async Task RunCancellationProbeAsync(
            CancellationToken cancellationToken)
        {
            ITransitionService transition = Transition();
            EnsureIdle(transition);

            bool restoreCovered = transition.IsCovered;
            float startAlpha = transition.Alpha;
            _lastProbe = "Cancellation probe running";

            using (CancellationTokenSource probeSource =
                   CancellationTokenSource.CreateLinkedTokenSource(
                       cancellationToken))
            {
                UniTask operation = restoreCovered
                    ? transition.RevealAsync(0.5f, probeSource.Token)
                    : transition.CoverAsync(0.5f, probeSource.Token);

                try
                {
                    await UniTask.Delay(
                        TimeSpan.FromMilliseconds(100),
                        DelayType.UnscaledDeltaTime,
                        PlayerLoopTiming.Update,
                        cancellationToken);

                    probeSource.Cancel();

                    try
                    {
                        await operation;
                        _lastProbe =
                            "Failed · operation ignored cancellation";
                    }
                    catch (OperationCanceledException)
                    {
                        bool rolledBack =
                            Math.Abs(transition.Alpha - startAlpha) <= 0.001f;

                        _lastProbe = rolledBack
                            ? "Passed · alpha rolled back"
                            : $"Failed · alpha={transition.Alpha:0.000}";
                    }
                }
                catch (OperationCanceledException)
                    when (cancellationToken.IsCancellationRequested)
                {
                    probeSource.Cancel();

                    try
                    {
                        await operation;
                    }
                    catch (OperationCanceledException)
                    {
                    }

                    throw;
                }
                finally
                {
                    RestoreImmediate(transition, restoreCovered);
                }
            }
        }

        private static void EnsureIdle(
            ITransitionService transition)
        {
            if (transition.PendingCount != 0)
            {
                throw new InvalidOperationException(
                    "Transition is busy. Wait for the current GameFlow " +
                    "operation before running a debug probe.");
            }
        }

        private static void RestoreImmediate(
            ITransitionService transition,
            bool covered)
        {
            if (transition.PendingCount != 0)
            {
                return;
            }

            try
            {
            try
            {
                if (covered)
                {
                    transition.SetCoveredImmediate();
                }
                else
                {
                    transition.SetRevealedImmediate();
                }
            }
            catch (ObjectDisposedException)
            {
                // Application shutdown owns the visual state now.
            }
            catch (InvalidOperationException)
            {
                // A new transition acquired ownership after the idle check.
            }
        }
            catch (ObjectDisposedException)
            {
                // Application shutdown owns the visual state now.
            }
            catch (InvalidOperationException)
            {
                // A new transition acquired ownership after the idle check.
            }
        }

        private ITransitionService Transition()
        {
            return _services.Get<ITransitionService>();
        }
    }
}
