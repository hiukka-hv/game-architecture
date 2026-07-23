using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Transition
{
    internal sealed class UnityTransitionService :
        ITransitionService,
        IDisposable
    {
        private const float CoveredThreshold = 0.999f;

        private readonly object _stateGate = new object();
        private readonly UnityTransitionView _view;
        private readonly SemaphoreSlim _transitionGate =
            new SemaphoreSlim(1, 1);
        private readonly CancellationTokenSource _shutdownSource =
            new CancellationTokenSource();

        private float _alpha;
        private int _activeTransition;
        private int _pendingCount;
        private bool _disposed;
        private bool _shutdownCancellationIssued;
        private bool _resourcesDisposed;

        public float Alpha => Volatile.Read(ref _alpha);

        public bool IsCovered =>
            Alpha >= CoveredThreshold;

        public bool IsTransitioning =>
            Volatile.Read(ref _activeTransition) != 0;

        public int PendingCount =>
            Volatile.Read(ref _pendingCount);

        public UnityTransitionService(
            UnityTransitionView view,
            TransitionConfig config)
        {
            _view = view
                ?? throw new ArgumentNullException(nameof(view));

            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            if (!PlayerLoopHelper.IsMainThread)
            {
                throw new InvalidOperationException(
                    "Unity transition service must be created on the Unity main thread.");
            }

            config.Validate();
            _view.Initialize(config.StartCovered);
            _alpha = _view.Alpha;
        }

        public UniTask CoverAsync(
            float duration,
            CancellationToken cancellationToken = default)
        {
            return TransitionAsync(
                1f,
                duration,
                cancellationToken);
        }

        public UniTask RevealAsync(
            float duration,
            CancellationToken cancellationToken = default)
        {
            return TransitionAsync(
                0f,
                duration,
                cancellationToken);
        }

        public void SetCoveredImmediate()
        {
            SetImmediate(1f);
        }

        public void SetRevealedImmediate()
        {
            SetImmediate(0f);
        }

        private async UniTask TransitionAsync(
            float targetAlpha,
            float duration,
            CancellationToken cancellationToken)
        {
            ValidateDuration(duration);

            CancellationTokenSource operationSource =
                BeginOperation(cancellationToken);
            CancellationToken operationToken = operationSource.Token;
            bool ownsGate = false;
            bool ownsVisualState = false;
            float startAlpha = Alpha;

            try
            {
                await _transitionGate.WaitAsync(operationToken);
                ownsGate = true;
                Interlocked.Exchange(ref _activeTransition, 1);

                operationToken.ThrowIfCancellationRequested();
                await UniTask.SwitchToMainThread(operationToken);

                startAlpha = _view.Alpha;
                WriteAlpha(startAlpha);
                ownsVisualState = true;

                if (Mathf.Approximately(startAlpha, targetAlpha))
                {
                    SetViewAlpha(targetAlpha);
                    return;
                }

                await FadeAsync(
                    startAlpha,
                    targetAlpha,
                    duration,
                    operationToken);
            }
            catch (OperationCanceledException)
            {
                if (ownsVisualState)
                {
                    await UniTask.SwitchToMainThread();
                    SetViewAlpha(startAlpha);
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

        private async UniTask FadeAsync(
            float startAlpha,
            float targetAlpha,
            float duration,
            CancellationToken cancellationToken)
        {
            if (duration <= 0f)
            {
                SetViewAlpha(targetAlpha);
                return;
            }

            float elapsed = 0f;

            while (elapsed < duration)
            {
                cancellationToken.ThrowIfCancellationRequested();
                elapsed += Time.unscaledDeltaTime;

                float progress = Mathf.Clamp01(elapsed / duration);
                float alpha = Mathf.Lerp(
                    startAlpha,
                    targetAlpha,
                    SmoothStep(progress));

                SetViewAlpha(alpha);

                await UniTask.Yield(
                    PlayerLoopTiming.Update,
                    cancellationToken);
            }

            SetViewAlpha(targetAlpha);
        }

        private void SetImmediate(float alpha)
        {
            if (!PlayerLoopHelper.IsMainThread)
            {
                throw new InvalidOperationException(
                    "Immediate transition operations must be called from the Unity main thread.");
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
                SetViewAlpha(alpha);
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

        private void SetViewAlpha(float alpha)
        {
            _view.SetAlpha(alpha);
            WriteAlpha(_view.Alpha);
        }

        private void WriteAlpha(float alpha)
        {
            Volatile.Write(ref _alpha, alpha);
        }

        private static float SmoothStep(float value)
        {
            return value * value * (3f - 2f * value);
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
                    "Transition duration must be finite and cannot be negative.");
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
