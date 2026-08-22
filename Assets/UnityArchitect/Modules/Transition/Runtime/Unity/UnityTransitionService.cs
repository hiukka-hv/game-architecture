using System;
using System.Runtime.CompilerServices;
using System.Threading;
using Cysharp.Threading.Tasks;

[assembly: InternalsVisibleTo(
    "UnityArchitect.Platforms.Unity.Transition.Tests")]

namespace UnityArchitect.Platforms.Unity.Transition
{
    internal sealed class UnityTransitionService :
        ITransitionService,
        IDisposable
    {
        private readonly object _stateGate = new object();
        private readonly UnityTransitionVisual _visual;
        private readonly UnityTransitionInputBlocker _inputBlocker;
        private readonly SemaphoreSlim _transitionGate =
            new SemaphoreSlim(1, 1);
        private readonly CancellationTokenSource _shutdownSource =
            new CancellationTokenSource();
        private readonly float _coverDuration;
        private readonly float _revealDuration;

        private int _covered;
        private int _activeTransition;
        private int _pendingCount;
        private bool _disposed;
        private bool _shutdownCancellationIssued;
        private bool _resourcesDisposed;

        public bool IsCovered =>
            Volatile.Read(ref _covered) != 0;

        public bool IsTransitioning =>
            Volatile.Read(ref _activeTransition) != 0;

        public UnityTransitionService(
            UnityTransitionVisual visual,
            UnityTransitionInputBlocker inputBlocker,
            TransitionConfig config)
        {
            _visual = visual
                ?? throw new ArgumentNullException(nameof(visual));

            _inputBlocker = inputBlocker
                ?? throw new ArgumentNullException(
                    nameof(inputBlocker));

            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            if (!PlayerLoopHelper.IsMainThread)
            {
                throw new InvalidOperationException(
                    "Unity transition service must be created on the " +
                    "Unity main thread.");
            }

            config.Validate();
            _visual.Validate();
            _inputBlocker.Validate();
            _coverDuration = config.CoverDuration;
            _revealDuration = config.RevealDuration;

            if (config.StartCovered)
            {
                _inputBlocker.SetBlocked(true);
                _visual.SetCoveredImmediate();
                WriteCovered(true);
            }
            else
            {
                _visual.SetRevealedImmediate();
                _inputBlocker.SetBlocked(false);
                WriteCovered(false);
            }
        }

        public UniTask CoverAsync(
            CancellationToken cancellationToken = default)
        {
            return CoverAsync(
                _coverDuration,
                cancellationToken);
        }

        public UniTask CoverAsync(
            float duration,
            CancellationToken cancellationToken = default)
        {
            return TransitionAsync(
                true,
                duration,
                cancellationToken);
        }

        public UniTask RevealAsync(
            CancellationToken cancellationToken = default)
        {
            return RevealAsync(
                _revealDuration,
                cancellationToken);
        }

        public UniTask RevealAsync(
            float duration,
            CancellationToken cancellationToken = default)
        {
            return TransitionAsync(
                false,
                duration,
                cancellationToken);
        }

        public void SetCoveredImmediate()
        {
            SetImmediate(true);
        }

        public void SetRevealedImmediate()
        {
            SetImmediate(false);
        }

        private async UniTask TransitionAsync(
            bool targetCovered,
            float duration,
            CancellationToken cancellationToken)
        {
            ValidateDuration(duration);

            CancellationTokenSource operationSource =
                BeginOperation(cancellationToken);
            CancellationToken operationToken = operationSource.Token;
            bool ownsGate = false;
            bool ownsPresentationState = false;
            bool startBlocked = false;
            bool startCovered = IsCovered;

            try
            {
                await _transitionGate.WaitAsync(operationToken);
                ownsGate = true;
                Interlocked.Exchange(ref _activeTransition, 1);

                operationToken.ThrowIfCancellationRequested();
                await UniTask.SwitchToMainThread(operationToken);

                startBlocked = _inputBlocker.IsBlocking;
                startCovered = IsCovered;
                ownsPresentationState = true;

                if (targetCovered)
                {
                    _inputBlocker.SetBlocked(true);
                    await _visual.CoverAsync(
                        duration,
                        operationToken);
                    WriteCovered(true);
                }
                else
                {
                    _inputBlocker.SetBlocked(true);
                    await _visual.RevealAsync(
                        duration,
                        operationToken);
                    _inputBlocker.SetBlocked(false);
                    WriteCovered(false);
                }
            }
            catch (Exception)
            {
                if (ownsPresentationState)
                {
                    await UniTask.SwitchToMainThread();
                    RestorePresentationState(
                        startCovered,
                        startBlocked);
                }

                throw;
            }
            finally
            {
                if (ownsGate)
                {
                    Interlocked.Exchange(ref _activeTransition, 0);
                    _transitionGate.Release();
                }

                operationSource.Dispose();
                EndOperation();
            }
        }

        private void SetImmediate(bool covered)
        {
            if (!PlayerLoopHelper.IsMainThread)
            {
                throw new InvalidOperationException(
                    "Immediate transition operations must be called from " +
                    "the Unity main thread.");
            }

            CancellationTokenSource operationSource =
                BeginOperation(default);
            bool ownsGate = false;

            try
            {
                operationSource.Token.ThrowIfCancellationRequested();
                ownsGate = _transitionGate.Wait(0);

                if (!ownsGate)
                {
                    throw new InvalidOperationException(
                        "An immediate transition cannot run while another " +
                        "transition operation is active or queued.");
                }

                operationSource.Token.ThrowIfCancellationRequested();

                if (covered)
                {
                    _inputBlocker.SetBlocked(true);
                    _visual.SetCoveredImmediate();
                }
                else
                {
                    _visual.SetRevealedImmediate();
                    _inputBlocker.SetBlocked(false);
                }

                WriteCovered(covered);
            }
            finally
            {
                if (ownsGate)
                {
                    _transitionGate.Release();
                }

                operationSource.Dispose();
                EndOperation();
            }
        }

        private CancellationTokenSource BeginOperation(
            CancellationToken cancellationToken)
        {
            lock (_stateGate)
            {
                ThrowIfDisposed();
                _pendingCount++;

                try
                {
                    return CancellationTokenSource.CreateLinkedTokenSource(
                        cancellationToken,
                        _shutdownSource.Token);
                }
                catch
                {
                    _pendingCount--;
                    throw;
                }
            }
        }

        private void EndOperation()
        {
            bool disposeResources = false;

            lock (_stateGate)
            {
                _pendingCount--;

                if (_disposed &&
                    _shutdownCancellationIssued &&
                    _pendingCount == 0 &&
                    !_resourcesDisposed)
                {
                    _resourcesDisposed = true;
                    disposeResources = true;
                }
            }

            if (disposeResources)
            {
                _shutdownSource.Dispose();
                _transitionGate.Dispose();
            }
        }

        private void WriteCovered(bool covered)
        {
            Volatile.Write(
                ref _covered,
                covered ? 1 : 0);
        }

        private void RestorePresentationState(
            bool covered,
            bool blocked)
        {
            try
            {
                if (covered)
                {
                    _visual.SetCoveredImmediate();
                }
                else
                {
                    _visual.SetRevealedImmediate();
                }
            }
            finally
            {
                try
                {
                    _inputBlocker.SetBlocked(blocked);
                }
                finally
                {
                    WriteCovered(covered);
                }
            }
        }

        private static void ValidateDuration(float duration)
        {
            if (float.IsNaN(duration) ||
                float.IsInfinity(duration) ||
                duration < 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(duration),
                    duration,
                    "Transition duration must be finite and cannot be " +
                    "negative.");
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(UnityTransitionService));
            }
        }

        public void Dispose()
        {
            lock (_stateGate)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
            }

            try
            {
                _shutdownSource.Cancel();
            }
            finally
            {
                bool disposeResources = false;

                lock (_stateGate)
                {
                    _shutdownCancellationIssued = true;

                    if (_pendingCount == 0 &&
                        !_resourcesDisposed)
                    {
                        _resourcesDisposed = true;
                        disposeResources = true;
                    }
                }

                if (disposeResources)
                {
                    _shutdownSource.Dispose();
                    _transitionGate.Dispose();
                }
            }
        }
    }
}
