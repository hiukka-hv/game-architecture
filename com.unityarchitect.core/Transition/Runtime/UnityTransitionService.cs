using System;
using System.Runtime.CompilerServices;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Systems.Logging;

[assembly: InternalsVisibleTo("UnityArchitect.Platforms.Unity.Transition.Tests")]

namespace UnityArchitect.Platforms.Unity.Transition
{
    internal sealed class UnityTransitionService : ITransitionService, IDisposable
    {
        private readonly object _stateGate = new object();
        private readonly UnityTransitionVisual _visual;
        private readonly UnityTransitionInputBlocker _inputBlocker;
        private readonly SemaphoreSlim _transitionGate = new SemaphoreSlim(1, 1);
        private readonly CancellationTokenSource _shutdownSource = new CancellationTokenSource();
        private readonly CancellationToken _visualDestroyToken;
        private readonly CancellationToken _blockerDestroyToken;
        private readonly CancellationToken _blockerCanvasDestroyToken;
        private readonly ILogService _log;
        private readonly float _coverDuration;
        private readonly float _revealDuration;

        private int _covered;
        private int _activeTransition;
        private int _pendingCount;
        private volatile bool _disposed;
        private bool _shutdownCancellationIssued;
        private bool _resourcesDisposed;

        public bool IsCovered => Volatile.Read(ref _covered) != 0;
        public bool IsTransitioning => Volatile.Read(ref _activeTransition) != 0;

        public UnityTransitionService(
            UnityTransitionVisual visual,
            UnityTransitionInputBlocker inputBlocker,
            TransitionConfig config,
            ILogService log = null)
        {
            if (!PlayerLoopHelper.IsMainThread)
            {
                throw new InvalidOperationException("Unity transition service must be created on the Unity main thread.");
            }

            _visual = visual != null ? visual : throw new ArgumentNullException(nameof(visual));
            _inputBlocker = inputBlocker != null ? inputBlocker : throw new ArgumentNullException(nameof(inputBlocker));
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            config.Validate();
            _log = log;
            _visual.Validate();
            _inputBlocker.Validate();
            _visualDestroyToken = _visual.GetCancellationTokenOnDestroy();
            _blockerDestroyToken = _inputBlocker.GetCancellationTokenOnDestroy();
            _blockerCanvasDestroyToken = _inputBlocker.CanvasGroup.gameObject.GetCancellationTokenOnDestroy();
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

        public UniTask CoverAsync(CancellationToken cancellationToken = default) => CoverAsync(_coverDuration, cancellationToken);
        public UniTask CoverAsync(
            float duration,
            CancellationToken cancellationToken = default) => TransitionAsync(true, duration, cancellationToken);
        public UniTask RevealAsync(CancellationToken cancellationToken = default) => RevealAsync(_revealDuration, cancellationToken);
        public UniTask RevealAsync(
            float duration,
            CancellationToken cancellationToken = default) => TransitionAsync(false, duration, cancellationToken);
        public void SetCoveredImmediate() => SetImmediate(true);
        public void SetRevealedImmediate() => SetImmediate(false);

        private async UniTask TransitionAsync(bool targetCovered, float duration, CancellationToken cancellationToken)
        {
            ValidateDuration(duration);
            CancellationTokenSource source = BeginOperation(cancellationToken);
            CancellationToken token = source.Token;
            bool ownsGate = false;
            bool ownsPresentation = false;
            bool startBlocked = false;
            bool startCovered = false;
            try
            {
                await _transitionGate.WaitAsync(token);
                ownsGate = true;
                Interlocked.Exchange(ref _activeTransition, 1);
                token.ThrowIfCancellationRequested();
                await UniTask.SwitchToMainThread(token);
                EnsurePresentationAvailable(token);
                startBlocked = _inputBlocker.IsBlocking;
                startCovered = IsCovered;
                ownsPresentation = true;
                _inputBlocker.SetBlocked(true);
                await PlayVisualAsync(targetCovered, duration, token);

                await UniTask.SwitchToMainThread();
                EnsurePresentationAvailable(token);
                if (!targetCovered)
                {
                    _inputBlocker.SetBlocked(false);
                }

                WriteCovered(targetCovered);
            }
            catch
            {
                if (ownsPresentation)
                {
                    try
                    {
                        await UniTask.SwitchToMainThread();
                        RestorePresentationState(startCovered, startBlocked);
                    }
                    catch (Exception recoveryException)
                    {
                        ReportFailure("Transition recovery failed.", recoveryException);
                    }
                }

                throw;
            }
            finally
            {
                FinishOperation(source, ownsGate, ownsGate);
            }
        }

        private void SetImmediate(bool covered)
        {
            if (!PlayerLoopHelper.IsMainThread)
            {
                throw new InvalidOperationException("Immediate transition operations must be called from the Unity main thread.");
            }

            CancellationTokenSource source = BeginOperation(default);
            CancellationToken token = source.Token;
            bool ownsGate = false;
            bool ownsPresentation = false;
            bool startBlocked = false;
            bool startCovered = false;
            try
            {
                token.ThrowIfCancellationRequested();
                ownsGate = _transitionGate.Wait(0);
                if (!ownsGate)
                {
                    throw new InvalidOperationException(
                        "An immediate transition cannot run while another transition operation owns the gate.");
                }

                EnsurePresentationAvailable(token);
                startBlocked = _inputBlocker.IsBlocking;
                startCovered = IsCovered;
                ownsPresentation = true;
                _inputBlocker.SetBlocked(true);
                ApplyVisualImmediate(covered);

                EnsurePresentationAvailable(token);
                if (!covered)
                {
                    _inputBlocker.SetBlocked(false);
                }

                WriteCovered(covered);
            }
            catch
            {
                if (ownsPresentation)
                {
                    RestorePresentationState(startCovered, startBlocked);
                }

                throw;
            }
            finally
            {
                FinishOperation(source, ownsGate, false);
            }
        }

        // Recovery failures never replace the primary exception, so they are reported here.
        private void ReportFailure(string message, Exception exception)
        {
            if (_log != null)
            {
                _log.Error(message, exception);
                return;
            }

            Debug.LogException(exception);
        }

        private void ApplyVisualImmediate(bool covered)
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

        private UniTask PlayVisualAsync(bool covered, float duration, CancellationToken token)
        {
            return covered ? _visual.CoverAsync(duration, token) : _visual.RevealAsync(duration, token);
        }

        private bool IsVisualAvailable => _visual != null && !_visualDestroyToken.IsCancellationRequested;
        private bool IsBlockerAvailable => _inputBlocker != null && _inputBlocker.CanvasGroup != null &&
            !_blockerDestroyToken.IsCancellationRequested && !_blockerCanvasDestroyToken.IsCancellationRequested;

        private void EnsurePresentationAvailable(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(UnityTransitionService));
            }

            if (!IsVisualAvailable || !IsBlockerAvailable)
            {
                throw new InvalidOperationException("Transition presentation is no longer available.");
            }

            _visual.Validate();
            token.ThrowIfCancellationRequested();
        }

        private void RestorePresentationState(bool covered, bool blocked)
        {
            if (_disposed)
            {
                return;
            }

            if (!IsVisualAvailable || !IsBlockerAvailable)
            {
                TryRestoreBlocker(true);
                return;
            }

            try
            {
                ApplyVisualImmediate(covered);
            }
            catch (Exception exception)
            {
                ReportFailure("Immediate transition failed.", exception);
                TryRestoreBlocker(true);
                return;
            }

            if (_disposed)
            {
                return;
            }

            if (!IsVisualAvailable || !IsBlockerAvailable)
            {
                TryRestoreBlocker(true);
                return;
            }

            if (TryRestoreBlocker(blocked))
            {
                WriteCovered(covered);
            }
        }

        private bool TryRestoreBlocker(bool blocked)
        {
            if (_disposed || !IsBlockerAvailable)
            {
                return false;
            }

            try
            {
                _inputBlocker.SetBlocked(blocked);
                return true;
            }
            catch (Exception exception)
            {
                ReportFailure("Transition input blocker could not be restored.", exception);
                return false;
            }
        }

        private CancellationTokenSource BeginOperation(CancellationToken cancellationToken)
        {
            lock (_stateGate)
            {
                if (_disposed)
                {
                    throw new ObjectDisposedException(nameof(UnityTransitionService));
                }

                cancellationToken.ThrowIfCancellationRequested();
                CancellationTokenSource source = CancellationTokenSource.CreateLinkedTokenSource(
                    cancellationToken, _shutdownSource.Token, _visualDestroyToken, _blockerDestroyToken, _blockerCanvasDestroyToken);
                _pendingCount++;
                return source;
            }
        }

        private void FinishOperation(CancellationTokenSource source, bool ownsGate, bool animated)
        {
            try
            {
                if (ownsGate)
                {
                    if (animated)
                    {
                        Interlocked.Exchange(ref _activeTransition, 0);
                    }

                    _transitionGate.Release();
                }
            }
            finally
            {
                try
                {
                    source.Dispose();
                }
                finally
                {
                    EndOperation();
                }
            }
        }

        private void EndOperation()
        {
            bool disposeResources;
            lock (_stateGate)
            {
                _pendingCount--;
                disposeResources = TryClaimResourceDisposalLocked();
            }

            if (disposeResources)
            {
                DisposeResources();
            }
        }

        private bool TryClaimResourceDisposalLocked()
        {
            if (!_disposed || !_shutdownCancellationIssued || _pendingCount != 0 || _resourcesDisposed)
            {
                return false;
            }

            _resourcesDisposed = true;
            return true;
        }

        private void DisposeResources()
        {
            _shutdownSource.Dispose();
            _transitionGate.Dispose();
        }

        private void WriteCovered(bool covered) => Volatile.Write(ref _covered, covered ? 1 : 0);

        private static void ValidateDuration(float duration)
        {
            if (float.IsNaN(duration) || float.IsInfinity(duration) || duration < 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(duration),
                    duration,
                    "Transition duration must be finite and cannot be negative.");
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
                bool disposeResources;
                lock (_stateGate)
                {
                    _shutdownCancellationIssued = true;
                    disposeResources = TryClaimResourceDisposalLocked();
                }

                if (disposeResources)
                {
                    DisposeResources();
                }
            }
        }
    }
}
