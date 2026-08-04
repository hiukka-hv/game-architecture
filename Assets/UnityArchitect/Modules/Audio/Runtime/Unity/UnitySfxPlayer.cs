using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Systems.Audio;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Audio
{
    internal sealed class UnitySfxPlayer : IDisposable
    {
        private readonly IResourceService _resources;
        private readonly IMainThreadDispatcher _dispatcher;
        private readonly Func<AudioChannel, float, float> _effectiveVolume;
        private readonly UnityAudioSourcePool _sourcePool;
        private readonly List<SfxPlayback> _playbacks;
        private bool _disposed;

        public UnitySfxPlayer(
            UnityAudioHost host,
            IResourceService resources,
            IMainThreadDispatcher dispatcher,
            Func<AudioChannel, float, float> effectiveVolume)
        {
            _resources = resources
                ?? throw new ArgumentNullException(nameof(resources));
            _dispatcher = dispatcher
                ?? throw new ArgumentNullException(nameof(dispatcher));
            _effectiveVolume = effectiveVolume
                ?? throw new ArgumentNullException(nameof(effectiveVolume));

            _sourcePool = new UnityAudioSourcePool(
                host ?? throw new ArgumentNullException(nameof(host)));
            _playbacks = new List<SfxPlayback>();
        }

        public async Task PlayAsync(
            string key,
            AudioPlayOptions options,
            CancellationToken cancellationToken)
        {
            ThrowIfDisposed();
            ValidateKey(key);

            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            IResourceHandle<AudioClip> handle =
                await _resources.LoadAsync<AudioClip>(
                    key,
                    cancellationToken);

            AudioSource source = null;
            SfxPlayback playback = null;

            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                await _dispatcher.InvokeAsync(
                    () =>
                    {
                        ThrowIfDisposed();

                        AudioClip clip = handle.Value;
                        if (clip == null)
                        {
                            throw new InvalidOperationException(
                                $"Audio resource '{key}' returned a null " +
                                "clip.");
                        }

                        source = _sourcePool.Rent();
                        playback =
                            new SfxPlayback(
                                source,
                                handle,
                                options.Volume);

                        source.clip = clip;
                        source.loop = false;
                        ApplyVolume(playback);

                        _playbacks.Add(playback);
                        source.Play();
                    },
                    cancellationToken);

                handle = null;

                using (cancellationToken.Register(
                           CancelPlayback,
                           playback))
                {
                    await playback.Completion;
                }
            }
            finally
            {
                IResourceHandle<AudioClip> fallbackHandle =
                    handle;

                await _dispatcher.InvokeAsync(
                    () =>
                    {
                        if (playback != null)
                        {
                            CleanupPlayback(playback);
                        }
                        else
                        {
                            fallbackHandle?.Release();

                            if (source != null)
                            {
                                _sourcePool.Return(source);
                            }
                        }
                    },
                    CancellationToken.None);
            }
        }

        public void Tick()
        {
            if (_disposed)
            {
                return;
            }

            for (int index = _playbacks.Count - 1;
                 index >= 0;
                 index--)
            {
                SfxPlayback playback =
                    _playbacks[index];

                if (!playback.IsCompleted &&
                    playback.Source != null &&
                    playback.Source.isPlaying)
                {
                    continue;
                }

                _playbacks.RemoveAt(index);

                try
                {
                    playback.Release(_sourcePool);
                    playback.Complete();
                }
                catch (Exception exception)
                {
                    playback.Fail(exception);
                }
            }
        }

        public void ApplyVolumes()
        {
            if (_disposed)
            {
                return;
            }

            for (int index = 0;
                 index < _playbacks.Count;
                 index++)
            {
                ApplyVolume(_playbacks[index]);
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            List<Exception> exceptions = null;

            for (int index = _playbacks.Count - 1;
                 index >= 0;
                 index--)
            {
                SfxPlayback playback =
                    _playbacks[index];

                try
                {
                    playback.Release(_sourcePool);
                }
                catch (Exception exception)
                {
                    AddException(ref exceptions, exception);
                }
                finally
                {
                    playback.FailForDisposal();
                }
            }

            _playbacks.Clear();

            try
            {
                _sourcePool.Dispose();
            }
            catch (Exception exception)
            {
                AddException(ref exceptions, exception);
            }

            if (exceptions != null)
            {
                throw new AggregateException(
                    "Unity SFX cleanup failed.",
                    exceptions);
            }
        }

        private void CleanupPlayback(
            SfxPlayback playback)
        {
            int index = _playbacks.IndexOf(playback);
            if (index >= 0)
            {
                _playbacks.RemoveAt(index);
            }

            playback.Release(_sourcePool);
        }

        private void ApplyVolume(
            SfxPlayback playback)
        {
            AudioSource source = playback.Source;
            if (source == null)
            {
                return;
            }

            source.volume =
                _effectiveVolume(
                    AudioChannel.Sfx,
                    playback.BaseVolume);
        }

        private static void CancelPlayback(
            object state)
        {
            ((SfxPlayback)state).Cancel();
        }

        private static void AddException(
            ref List<Exception> exceptions,
            Exception exception)
        {
            if (exceptions == null)
            {
                exceptions = new List<Exception>();
            }

            exceptions.Add(exception);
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

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(UnitySfxPlayer));
            }
        }

        private sealed class SfxPlayback
        {
            private readonly TaskCompletionSource<bool> _completion;
            private IResourceHandle<AudioClip> _handle;
            private int _released;

            public AudioSource Source { get; private set; }

            public float BaseVolume { get; }

            public Task Completion =>
                _completion.Task;

            public bool IsCompleted =>
                _completion.Task.IsCompleted;

            public SfxPlayback(
                AudioSource source,
                IResourceHandle<AudioClip> handle,
                float baseVolume)
            {
                Source = source
                    ?? throw new ArgumentNullException(nameof(source));
                _handle = handle
                    ?? throw new ArgumentNullException(nameof(handle));
                BaseVolume = baseVolume;
                _completion =
                    new TaskCompletionSource<bool>(
                        TaskCreationOptions.RunContinuationsAsynchronously);
            }

            public void Complete()
            {
                _completion.TrySetResult(true);
            }

            public void Cancel()
            {
                _completion.TrySetCanceled();
            }

            public void FailForDisposal()
            {
                _completion.TrySetException(
                    new ObjectDisposedException(
                        nameof(UnitySfxPlayer)));
            }

            public void Fail(
                Exception exception)
            {
                _completion.TrySetException(
                    exception ??
                    throw new ArgumentNullException(nameof(exception)));
            }

            public void Release(
                UnityAudioSourcePool sourcePool)
            {
                if (Interlocked.Exchange(
                        ref _released,
                        1) != 0)
                {
                    return;
                }

                AudioSource source = Source;
                Source = null;

                Exception releaseException = null;

                try
                {
                    _handle.Release();
                }
                catch (Exception exception)
                {
                    releaseException = exception;
                }
                finally
                {
                    _handle = null;
                }

                try
                {
                    sourcePool.Return(source);
                }
                catch (Exception returnException)
                {
                    if (releaseException != null)
                    {
                        throw new AggregateException(
                            "SFX resource and source cleanup both failed.",
                            releaseException,
                            returnException);
                    }

                    throw;
                }

                if (releaseException != null)
                {
                    throw releaseException;
                }
            }
        }
    }
}
