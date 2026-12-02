using System;
using System.Runtime.ExceptionServices;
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

        public async Task PlayAsync(string key, MusicPlayOptions options, CancellationToken cancellationToken)
        {
            ThrowIfDisposed();
            ValidateKey(key);

            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            await _operationGate.WaitAsync(cancellationToken);
            var state = new PlayState();

            try
            {
                ThrowIfDisposed();
                state.Pending = await _resources.LoadAsync<AudioClip>(key, cancellationToken);
                AudioClip clip = await _dispatcher.InvokeAsync(() => RequireClip(key, state.Pending), cancellationToken);

                await StopCurrentAsync(options.FadeDuration, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();

                await _dispatcher.InvokeAsync(() => CommitPlayback(state, clip, options), cancellationToken);
                await FadeAsync(0f, 1f, options.FadeDuration, cancellationToken);
            }
            catch (Exception operationFailure)
            {
                await CleanUpFailedPlayAsync(state, operationFailure);
                throw;
            }
            finally
            {
                _operationGate.Release();
            }
        }

        private static AudioClip RequireClip(string key, IResourceHandle<AudioClip> handle)
        {
            AudioClip clip = handle.Value;

            if (clip == null)
            {
                throw new InvalidOperationException($"Audio resource '{key}' returned a null clip.");
            }

            return clip;
        }

        /// <summary>Runs on the main thread: takes ownership of the handle and starts the clip silently.</summary>
        private void CommitPlayback(PlayState state, AudioClip clip, MusicPlayOptions options)
        {
            ThrowIfDisposed();

            // Transfer ownership before source mutation so partial commits can be rolled back.
            state.Committed = state.Pending;
            _musicHandle = state.Committed;
            state.Pending = null;

            _baseVolume = options.Volume;
            _fadeFactor = 0f;
            _source.clip = clip;
            _source.loop = options.Loop;
            ApplyVolume();
            _source.Play();
        }

        private async Task CleanUpFailedPlayAsync(PlayState state, Exception operationFailure)
        {
            try
            {
                if (state.Pending != null)
                {
                    await _dispatcher.InvokeAsync(state.Pending.Release, CancellationToken.None);
                }
                else if (state.Committed != null)
                {
                    await CleanupCommittedMusicAsync(state.Committed);
                }
            }
            catch (Exception cleanupFailure)
            {
                throw new AggregateException(
                    "Music operation and cleanup both failed.",
                    operationFailure,
                    cleanupFailure);
            }
        }

        /// <summary>Tracks which handle the failed operation still owns: pending until committed, then committed.</summary>
        private sealed class PlayState
        {
            public IResourceHandle<AudioClip> Pending { get; set; }
            public IResourceHandle<AudioClip> Committed { get; set; }
        }

        public async Task StopAsync(float fadeDuration, CancellationToken cancellationToken)
        {
            ThrowIfDisposed();
            ValidateFadeDuration(fadeDuration);

            await _operationGate.WaitAsync(cancellationToken);

            try
            {
                ThrowIfDisposed();
                await StopCurrentAsync(fadeDuration, cancellationToken);
            }
            finally
            {
                _operationGate.Release();
            }
        }

        public void Tick(float unscaledDeltaTime)
        {
            if (_disposed)
            {
                return;
            }

            FadeOperation operation = _fade;
            if (operation == null)
            {
                if (_source == null && _musicHandle != null)
                {
                    ReleaseCurrentMusic();
                }

                return;
            }

            if (operation.Task.IsCompleted)
            {
                DetachFade(operation);
                return;
            }

            try
            {
                ThrowIfSourceDestroyed();
                operation.Elapsed += unscaledDeltaTime;
                float progress = Mathf.Clamp01(operation.Elapsed / operation.Duration);
                _fadeFactor = Mathf.Lerp(operation.From, operation.To, progress);
                ApplyVolume();

                if (progress < 1f)
                {
                    return;
                }

                DetachFade(operation);
                operation.Complete();
            }
            catch (Exception exception)
            {
                DetachFade(operation);
                operation.Fail(exception);
            }
        }

        public void ApplyVolume()
        {
            if (_disposed || _source == null)
            {
                return;
            }

            _source.volume = _effectiveVolume(AudioChannel.Music, _baseVolume) * _fadeFactor;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            FadeOperation fade = _fade;
            if (fade != null)
            {
                DetachFade(fade);
                fade.FailForDisposal();
            }

            ReleaseCurrentMusic();
        }

        private async Task StopCurrentAsync(float fadeDuration, CancellationToken cancellationToken)
        {
            var snapshot = await _dispatcher.InvokeAsync(
                () =>
                {
                    ThrowIfDisposed();
                    return (Handle: _musicHandle, ShouldFade: ShouldFadeCurrentMusic(), Factor: _fadeFactor);
                },
                cancellationToken);

            try
            {
                if (snapshot.ShouldFade)
                {
                    await FadeAsync(snapshot.Factor, 0f, fadeDuration, cancellationToken);
                }

                await _dispatcher.InvokeAsync(
                    () =>
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        ReleaseCurrentMusic();
                    },
                    CancellationToken.None);
            }
            catch (Exception operationFailure)
            {
                try
                {
                    await _dispatcher.InvokeAsync(
                        () =>
                        {
                            if (_disposed || snapshot.Handle == null || !ReferenceEquals(_musicHandle, snapshot.Handle))
                            {
                                return;
                            }

                            if (_source == null)
                            {
                                ReleaseCurrentMusic();
                            }
                            else if (snapshot.ShouldFade)
                            {
                                _fadeFactor = snapshot.Factor;
                                ApplyVolume();
                            }
                        },
                        CancellationToken.None);
                }
                catch (Exception rollbackFailure)
                {
                    throw new AggregateException("Music stop and rollback both failed.", operationFailure, rollbackFailure);
                }

                throw;
            }
        }

        private bool ShouldFadeCurrentMusic()
        {
            if (_musicHandle == null || _source == null || !_source.isActiveAndEnabled || _source.clip == null)
            {
                return false;
            }

            return (AudioListener.pause && !_source.ignoreListenerPause) || _source.isPlaying;
        }

        private Task CleanupCommittedMusicAsync(IResourceHandle<AudioClip> committedHandle)
        {
            return _dispatcher.InvokeAsync(
                () =>
                {
                    if (!ReferenceEquals(_musicHandle, committedHandle))
                    {
                        return;
                    }

                    ReleaseCurrentMusic();
                },
                CancellationToken.None);
        }

        private async Task FadeAsync(float from, float to, float duration, CancellationToken cancellationToken)
        {
            if (duration <= 0f)
            {
                await _dispatcher.InvokeAsync(
                    () =>
                    {
                        ThrowIfDisposed();
                        ThrowIfSourceDestroyed();
                        _fadeFactor = to;
                        ApplyVolume();
                    },
                    cancellationToken);
                return;
            }

            FadeOperation operation = null;
            try
            {
                await _dispatcher.InvokeAsync(
                    () =>
                    {
                        ThrowIfDisposed();
                        ThrowIfSourceDestroyed();
                        if (_fade != null)
                        {
                            throw new InvalidOperationException("A music fade is already active.");
                        }

                        _fadeFactor = from;
                        ApplyVolume();
                        operation = new FadeOperation(from, to, duration);
                        _fade = operation;
                    },
                    cancellationToken);

                using (cancellationToken.Register(() => operation.Cancel(cancellationToken)))
                {
                    await operation.Task;
                }
            }
            catch (Exception operationFailure)
            {
                try
                {
                    if (operation != null && !operation.IsDetached)
                    {
                        await _dispatcher.InvokeAsync(() => DetachFade(operation), CancellationToken.None);
                    }
                }
                catch (Exception cleanupFailure)
                {
                    throw new AggregateException("Music fade and cleanup both failed.", operationFailure, cleanupFailure);
                }

                throw;
            }
        }

        private void DetachFade(FadeOperation operation)
        {
            if (ReferenceEquals(_fade, operation))
            {
                _fade = null;
            }

            operation.MarkDetached();
        }

        private void ReleaseCurrentMusic()
        {
            IResourceHandle<AudioClip> handle = _musicHandle;
            _musicHandle = null;
            _fadeFactor = 0f;

            Exception sourceFailure = null;
            try
            {
                if (_source != null)
                {
                    _source.Stop();
                    _source.clip = null;
                    ApplyVolume();
                }
            }
            catch (Exception exception)
            {
                sourceFailure = exception;
            }

            try
            {
                handle?.Release();
            }
            catch (Exception releaseFailure)
            {
                if (sourceFailure != null)
                {
                    throw new AggregateException("Music source and resource cleanup both failed.", sourceFailure, releaseFailure);
                }

                throw;
            }

            if (sourceFailure != null)
            {
                ExceptionDispatchInfo.Capture(sourceFailure).Throw();
            }
        }

        private void ThrowIfSourceDestroyed()
        {
            if (_source == null)
            {
                throw new InvalidOperationException("The music AudioSource has been destroyed.");
            }
        }

        private static void ValidateKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("Audio key cannot be null or whitespace.", nameof(key));
            }
        }

        private static void ValidateFadeDuration(float fadeDuration)
        {
            if (float.IsNaN(fadeDuration) ||
                float.IsInfinity(fadeDuration) ||
                fadeDuration < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(fadeDuration), fadeDuration, "Fade duration cannot be negative.");
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(UnityMusicPlayer));
            }
        }

        private sealed class FadeOperation
        {
            private readonly TaskCompletionSource<bool> _completion;
            private volatile bool _detached;

            public float From { get; }

            public float To { get; }

            public float Duration { get; }

            public float Elapsed { get; set; }

            public Task Task => _completion.Task;
            public bool IsDetached => _detached;

            public FadeOperation(float from, float to, float duration)
            {
                From = from;
                To = to;
                Duration = duration;
                _completion =
                    new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            }

            public void Complete()
            {
                _completion.TrySetResult(true);
            }

            public void MarkDetached() => _detached = true;

            public void Cancel(CancellationToken cancellationToken) => _completion.TrySetCanceled(cancellationToken);

            public void Fail(Exception exception) => _completion.TrySetException(exception);

            public void FailForDisposal() => Fail(new ObjectDisposedException(nameof(UnityMusicPlayer)));
        }
    }
}
