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

        private bool _isTransitioning;
        private bool _disposed;

        public bool IsCovered =>
            _view.IsCovered;

        public bool IsTransitioning =>
            _isTransitioning;

        public UnityTransitionService(
            UnityTransitionView view)
        {
            _view = view
                ?? throw new ArgumentNullException(nameof(view));

            _transitionGate =
                new SemaphoreSlim(1, 1);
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

            await _transitionGate.WaitAsync(
                cancellationToken);

            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                _isTransitioning = true;

                await UniTask.SwitchToMainThread(
                    cancellationToken);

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
                        cancellationToken);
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
            if (duration < 0f)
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

            _transitionGate.Dispose();
        }
    }
}