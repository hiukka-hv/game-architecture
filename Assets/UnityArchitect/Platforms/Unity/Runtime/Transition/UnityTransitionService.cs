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
        private readonly UnityTransitionView _view;
        private readonly SemaphoreSlim _transitionGate;
        private readonly CancellationTokenSource _shutdownSource;

        private volatile bool _isTransitioning;
        private volatile bool _disposed;

        public bool IsCovered =>
            _view.IsCovered;

        public bool IsTransitioning =>
            _isTransitioning;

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

            _view.Initialize(
                config.StartCovered);

            _transitionGate =
                new SemaphoreSlim(1, 1);

            _shutdownSource =
                new CancellationTokenSource();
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
            ThrowIfDisposed();
            ValidateDuration(duration);

            using (CancellationTokenSource operationSource =
                   CancellationTokenSource.CreateLinkedTokenSource(
                       cancellationToken,
                       _shutdownSource.Token))
            {
                CancellationToken operationToken =
                    operationSource.Token;

                await _transitionGate.WaitAsync(
                    operationToken);

                try
                {
                    ThrowIfDisposed();
                    operationToken.ThrowIfCancellationRequested();

                    _isTransitioning = true;

                    await UniTask.SwitchToMainThread(
                        operationToken);

                    float startAlpha =
                        _view.Alpha;

                    if (Mathf.Approximately(
                            startAlpha,
                            targetAlpha))
                    {
                        _view.SetAlpha(targetAlpha);

                        return;
                    }

                    try
                    {
                        await FadeAsync(
                            startAlpha,
                            targetAlpha,
                            duration,
                            operationToken);
                    }
                    catch (OperationCanceledException)
                    {
                        await UniTask.SwitchToMainThread();

                        _view.SetAlpha(targetAlpha);

                        throw;
                    }
                }
                finally
                {
                    _isTransitioning = false;
                    _transitionGate.Release();
                }
            }
        }

        private async UniTask FadeAsync(
            float startAlpha,
            float targetAlpha,
            float duration,
            CancellationToken cancellationToken)
        {
            await UniTask.SwitchToMainThread(
                cancellationToken);

            if (duration <= 0f)
            {
                _view.SetAlpha(targetAlpha);

                return;
            }

            float elapsed = 0f;

            while (elapsed < duration)
            {
                cancellationToken.ThrowIfCancellationRequested();

                elapsed +=
                    Time.unscaledDeltaTime;

                float progress =
                    Mathf.Clamp01(
                        elapsed / duration);

                float easedProgress =
                    SmoothStep(progress);

                float alpha =
                    Mathf.Lerp(
                        startAlpha,
                        targetAlpha,
                        easedProgress);

                _view.SetAlpha(alpha);

                await UniTask.Yield(
                    PlayerLoopTiming.Update,
                    cancellationToken);
            }

            _view.SetAlpha(targetAlpha);
        }

        private void SetImmediate(
            float alpha)
        {
            ThrowIfDisposed();

            if (!PlayerLoopHelper.IsMainThread)
            {
                throw new InvalidOperationException(
                    "Immediate transition operations must be called from the Unity main thread.");
            }

            if (_isTransitioning)
            {
                throw new InvalidOperationException(
                    "An immediate transition cannot run while an animated transition is active.");
            }

            _view.SetAlpha(alpha);
        }

        private static float SmoothStep(
            float value)
        {
            return value *
                   value *
                   (3f - 2f * value);
        }

        private static void ValidateDuration(
            float duration)
        {
            if (float.IsNaN(duration) ||
                float.IsInfinity(duration) ||
                duration < 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(duration),
                    duration,
                    "Transition duration cannot be negative.");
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
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _shutdownSource.Cancel();
            _shutdownSource.Dispose();
        }
    }
}
