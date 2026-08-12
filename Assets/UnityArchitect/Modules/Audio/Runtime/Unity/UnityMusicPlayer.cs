using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Systems.Audio;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Audio
{
    internal sealed class UnityMusicPlayer : IDisposable
    {
        private readonly AudioSource _source;
        private readonly IResourceService _resources;
        private readonly IMainThreadDispatcher _dispatcher;
        private readonly Func<AudioChannel, float, float> _effectiveVolume;
        private readonly SemaphoreSlim _operationGate;

        private IResourceHandle<AudioClip> _musicHandle;
        private FadeOperation _fade;
        private float _baseVolume = 1f;
        private float _fadeFactor = 1f;
        private bool _disposed;

        public UnityMusicPlayer(
            AudioSource source,
            IResourceService resources,
            IMainThreadDispatcher dispatcher,
            Func<AudioChannel, float, float> effectiveVolume)
        {
            _source = source
                ?? throw new ArgumentNullException(nameof(source));
            _resources = resources
                ?? throw new ArgumentNullException(nameof(resources));
            _dispatcher = dispatcher
                ?? throw new ArgumentNullException(nameof(dispatcher));
            _effectiveVolume = effectiveVolume
                ?? throw new ArgumentNullException(nameof(effectiveVolume));
            _operationGate = new SemaphoreSlim(1, 1);
        }

        public async Task PlayAsync(
            string key,
            MusicPlayOptions options,
            CancellationToken cancellationToken)
        {
            ThrowIfDisposed();
            ValidateKey(key);

            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            await _operationGate.WaitAsync(cancellationToken);

            IResourceHandle<AudioClip> newHandle = null;

            try
            {
                ThrowIfDisposed();

                newHandle =
                    await _resources.LoadAsync<AudioClip>(
                        key,
                        cancellationToken);

                AudioClip clip = newHandle.Value;
                if (clip == null)
                {
                    throw new InvalidOperationException(
                        $"Audio resource '{key}' returned a null clip.");
                }

                await StopCurrentAsync(
                    options.FadeDuration,
                    cancellationToken);

                cancellationToken.ThrowIfCancellationRequested();

                IResourceHandle<AudioClip> committedHandle =
                    newHandle;

                await _dispatcher.InvokeAsync(
                    () =>
                    {
                        ThrowIfDisposed();

                        _baseVolume = options.Volume;
                        _fadeFactor = 0f;
                        _source.clip = clip;
                        _source.loop = options.Loop;
                        ApplyVolume();
                        _source.Play();
                        _musicHandle = committedHandle;
                    },
                    cancellationToken);

                newHandle = null;

                try
                {
                    await FadeAsync(
                        0f,
                        1f,
                        options.FadeDuration,
                        cancellationToken);
                }
                catch
                {
                    await CleanupCommittedMusicAsync(
                        committedHandle);
                    throw;
                }
            }
            finally
            {
                IResourceHandle<AudioClip> cleanupHandle =
                    newHandle;

                if (cleanupHandle != null)
                {
                    await _dispatcher.InvokeAsync(
                        cleanupHandle.Release,
                        CancellationToken.None);
                }

                _operationGate.Release();
            }
        }

        public async Task StopAsync(
            float fadeDuration,
            CancellationToken cancellationToken)
        {
            ThrowIfDisposed();
            ValidateFadeDuration(fadeDuration);

            await _operationGate.WaitAsync(cancellationToken);

            try
            {
                ThrowIfDisposed();
                await StopCurrentAsync(
                    fadeDuration,
                    cancellationToken);
            }
            finally
            {
                _operationGate.Release();
            }
        }

        public void Tick(
            float unscaledDeltaTime)
        {
            if (_disposed || _fade == null)
            {
                return;
            }

            FadeOperation operation = _fade;
            operation.Elapsed += unscaledDeltaTime;

            float progress = Mathf.Clamp01(
                operation.Elapsed / operation.Duration);

            _fadeFactor = Mathf.Lerp(
                operation.From,
                operation.To,
                progress);

            ApplyVolume();

            if (progress < 1f)
            {
                return;
            }

            _fade = null;
            operation.Complete();
        }

        public void ApplyVolume()
        {
            if (_disposed)
            {
                return;
            }

            _source.volume =
                _effectiveVolume(
                    AudioChannel.Music,
                    _baseVolume) *
                _fadeFactor;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            FadeOperation fade = _fade;
            _fade = null;
            fade?.FailForDisposal();

            if (_source != null)
            {
                _source.Stop();
                _source.clip = null;
            }

            _musicHandle?.Release();
            _musicHandle = null;
        }

        private async Task StopCurrentAsync(
            float fadeDuration,
            CancellationToken cancellationToken)
        {
            bool isPlaying =
                await _dispatcher.InvokeAsync(
                    () => !_disposed && _source.isPlaying,
                    cancellationToken);

            if (isPlaying)
            {
                float previousFadeFactor = _fadeFactor;

                try
                {
                    await FadeAsync(
                        previousFadeFactor,
                        0f,
                        fadeDuration,
                        cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    await _dispatcher.InvokeAsync(
                        () =>
                        {
                            if (_disposed)
                            {
                                return;
                            }

                            _fadeFactor = previousFadeFactor;
                            ApplyVolume();
                        },
                        CancellationToken.None);

                    throw;
                }
            }

            await _dispatcher.InvokeAsync(
                ReleaseCurrentMusic,
                CancellationToken.None);
        }

        private Task CleanupCommittedMusicAsync(
            IResourceHandle<AudioClip> committedHandle)
        {
            return _dispatcher.InvokeAsync(
                () =>
                {
                    if (!ReferenceEquals(
                            _musicHandle,
                            committedHandle))
                    {
                        return;
                    }

                    ReleaseCurrentMusic();
                },
                CancellationToken.None);
        }

        private async Task FadeAsync(
            float from,
            float to,
            float duration,
            CancellationToken cancellationToken)
        {
            if (duration <= 0f)
            {
                await _dispatcher.InvokeAsync(
                    () =>
                    {
                        ThrowIfDisposed();
                        _fadeFactor = to;
                        ApplyVolume();
                    },
                    cancellationToken);

                return;
            }

            FadeOperation operation = null;

            await _dispatcher.InvokeAsync(
                () =>
                {
                    ThrowIfDisposed();

                    if (_fade != null)
                    {
                        throw new InvalidOperationException(
                            "A music fade is already active.");
                    }

                    operation =
                        new FadeOperation(
                            from,
                            to,
                            duration);

                    _fade = operation;
                    _fadeFactor = from;
                    ApplyVolume();
                },
                cancellationToken);

            try
            {
                await AwaitWithCancellationAsync(
                    operation.Task,
                    cancellationToken);
            }
            finally
            {
                await _dispatcher.InvokeAsync(
                    () =>
                    {
                        if (ReferenceEquals(_fade, operation))
                        {
                            _fade = null;
                        }
                    },
                    CancellationToken.None);
            }
        }

        private void ReleaseCurrentMusic()
        {
            _source.Stop();
            _source.clip = null;
            _fadeFactor = 0f;
            ApplyVolume();

            _musicHandle?.Release();
            _musicHandle = null;
        }

        private static async Task AwaitWithCancellationAsync(
            Task task,
            CancellationToken cancellationToken)
        {
            if (!cancellationToken.CanBeCanceled ||
                task.IsCompleted)
            {
                await task;
                return;
            }

            cancellationToken.ThrowIfCancellationRequested();

            TaskCompletionSource<bool> cancellation =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            using (cancellationToken.Register(
                       state =>
                           ((TaskCompletionSource<bool>)state)
                           .TrySetResult(true),
                       cancellation))
            {
                Task completed = await Task.WhenAny(
                    task,
                    cancellation.Task);

                if (!ReferenceEquals(completed, task))
                {
                    throw new OperationCanceledException(
                        cancellationToken);
                }
            }

            await task;
        }

        private static void ValidateKey(
            string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException(
                    "Audio key cannot be null or whitespace.",
                    nameof(key));
            }
        }

        private static void ValidateFadeDuration(
            float fadeDuration)
        {
            if (float.IsNaN(fadeDuration) ||
                float.IsInfinity(fadeDuration) ||
                fadeDuration < 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(fadeDuration),
                    fadeDuration,
                    "Fade duration cannot be negative.");
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(UnityMusicPlayer));
            }
        }

        private sealed class FadeOperation
        {
            private readonly TaskCompletionSource<bool> _completion;

            public float From { get; }

            public float To { get; }

            public float Duration { get; }

            public float Elapsed { get; set; }

            public Task Task =>
                _completion.Task;

            public FadeOperation(
                float from,
                float to,
                float duration)
            {
                From = from;
                To = to;
                Duration = duration;
                _completion =
                    new TaskCompletionSource<bool>(
                        TaskCreationOptions.RunContinuationsAsynchronously);
            }

            public void Complete()
            {
                _completion.TrySetResult(true);
            }

            public void FailForDisposal()
            {
                _completion.TrySetException(
                    new ObjectDisposedException(
                        nameof(UnityMusicPlayer)));
            }
        }
    }
}
