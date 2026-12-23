using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.GameFlow
{
    /// <summary>Runs a configured pipeline once: phases in order, steps sequentially or in parallel.</summary>
    /// <remarks>
    /// When configured, a timeout bounds each step attempt. A timed-out attempt is cancelled
    /// and awaited for <see cref="AbandonGraceSeconds"/> so cooperative cleanup
    /// finishes before any retry. An attempt still running past grace is a
    /// terminal failure; the phase retains its task and cancellation source
    /// until execution settles, even when cleanup has no finite bound.
    /// Background work that outlives the attempt must use its own lifetime.
    /// </remarks>
    internal sealed partial class GameFlow : IGameFlow, IDisposable
    {
        internal const float AbandonGraceSeconds = 2f;
        internal const float MaximumFrameSeconds = 1f;

        private readonly IReadOnlyList<RuntimePhase> _phases;
        private readonly GameFlowContext _context;
        private readonly GameFlowDiagnostics _diagnostics;
        private readonly GameFlowProgress _progress;
        private readonly CancellationTokenSource _shutdownSource;
        private readonly object _lifecycleGate = new object();

        private bool _runStarted;
        private bool _runActive;
        private bool _disposed;
        private bool _shutdownCancellationIssued;
        private bool _shutdownDisposed;
        private int _isCompleted;

        public bool IsCompleted => Volatile.Read(ref _isCompleted) != 0;

        public GameFlow(
            GameFlowPipelineConfig pipelineConfig,
            IServiceProvider serviceProvider,
            ISharedServiceProvider sharedServices,
            GameFlowDiagnostics diagnostics,
            GameFlowProgress progress)
        {
            if (pipelineConfig == null)
            {
                throw new ArgumentNullException(nameof(pipelineConfig));
            }

            _context = new GameFlowContext(serviceProvider, sharedServices);
            _diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
            _progress = progress ?? throw new ArgumentNullException(nameof(progress));

            IReadOnlyList<IGameFlowFailureHandler> failureHandlers = serviceProvider.GetServices<IGameFlowFailureHandler>();

            _phases = BuildPhases(pipelineConfig, failureHandlers, _progress);
            _shutdownSource = new CancellationTokenSource();
        }

        public async UniTask RunAsync(CancellationToken cancellationToken = default)
        {
            CancellationTokenSource operationSource;

            lock (_lifecycleGate)
            {
                ThrowIfDisposedLocked();

                if (_runStarted)
                {
                    throw new InvalidOperationException("Game flow has already started and cannot be run again.");
                }

                _runStarted = true;
                _runActive = true;

                try
                {
                    operationSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _shutdownSource.Token);
                }
                catch
                {
                    _runStarted = false;
                    _runActive = false;
                    throw;
                }
            }

            try
            {
                _diagnostics.BeginRun();
                _progress.BeginRun();

                await RunPhasesAsync(operationSource.Token);
                operationSource.Token.ThrowIfCancellationRequested();

                Volatile.Write(ref _isCompleted, 1);

                _diagnostics.CompleteRun(GameFlowRunState.Succeeded);
            }
            catch (OperationCanceledException exception)
            {
                if (cancellationToken.IsCancellationRequested && exception.CancellationToken != cancellationToken)
                {
                    OperationCanceledException callerCancellation =
                        new OperationCanceledException(GameFlowDiagnosticError.Message(exception), exception, cancellationToken);

                    _diagnostics.CompleteRun(GameFlowRunState.Cancelled, callerCancellation);
                    throw callerCancellation;
                }

                _diagnostics.CompleteRun(GameFlowRunState.Cancelled, exception);
                throw;
            }
            catch (Exception exception)
            {
                _diagnostics.CompleteRun(GameFlowRunState.Failed, exception);
                throw;
            }
            finally
            {
                operationSource.Dispose();
                CompleteRunLifecycle();
            }
        }

        private async UniTask RunPhasesAsync(CancellationToken cancellationToken)
        {
            for (int phaseIndex = 0; phaseIndex < _phases.Count; phaseIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                await _phases[phaseIndex].ExecuteAsync(_context, _diagnostics, _progress, cancellationToken);
            }
        }

        private static IReadOnlyList<RuntimePhase> BuildPhases(
            GameFlowPipelineConfig pipelineConfig,
            IReadOnlyList<IGameFlowFailureHandler> failureHandlers,
            GameFlowProgress progress)
        {
            pipelineConfig.Validate();

            IReadOnlyList<GameFlowPhase> configuredPhases = pipelineConfig.Phases;

            RuntimePhase[] phases = new RuntimePhase[configuredPhases.Count];

            for (int index = 0; index < configuredPhases.Count; index++)
            {
                phases[index] = new RuntimePhase(configuredPhases[index], failureHandlers, progress);
            }

            return phases;
        }

        private void ThrowIfDisposedLocked()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(GameFlow));
            }
        }

        public void Dispose()
        {
            lock (_lifecycleGate)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
            }

            Exception cancellationFailure = null;

            try
            {
                _shutdownSource.Cancel();
            }
            catch (Exception exception)
            {
                cancellationFailure = exception;
            }
            finally
            {
                bool disposeSource;

                lock (_lifecycleGate)
                {
                    _shutdownCancellationIssued = true;
                    disposeSource = !_runActive && !_shutdownDisposed;

                    if (disposeSource)
                    {
                        _shutdownDisposed = true;
                    }
                }

                if (disposeSource)
                {
                    _shutdownSource.Dispose();
                }
            }

            if (cancellationFailure != null)
            {
                throw new InvalidOperationException(
                    "Game flow cancellation callbacks failed during disposal. " +
                    "The flow remains disposed and cancellation remains active.",
                    cancellationFailure);
            }
        }

        private void CompleteRunLifecycle()
        {
            bool disposeSource;

            lock (_lifecycleGate)
            {
                _runActive = false;
                disposeSource = _disposed && _shutdownCancellationIssued && !_shutdownDisposed;

                if (disposeSource)
                {
                    _shutdownDisposed = true;
                }
            }

            if (disposeSource)
            {
                _shutdownSource.Dispose();
            }
        }
    }
}
