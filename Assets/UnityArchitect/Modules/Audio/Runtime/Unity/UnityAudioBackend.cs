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
    internal sealed class UnityAudioBackend :
        IAudioBackend,
        IDisposable
    {
        private readonly UnityAudioHost _host;
        private readonly IResourceService _resources;
        private readonly IMainThreadDispatcher _dispatcher;
        private readonly SemaphoreSlim _musicGate;
        private readonly List<SfxPlayback> _sfxPlaybacks;
        private readonly CancellationTokenSource _shutdownSource;

        private IResourceHandle<AudioClip> _musicHandle;

        private float _masterVolume;
        private float _musicVolume;
        private float _sfxVolume;
        private float _musicBaseVolume;
        private float _musicFadeFactor;

        private bool _masterMuted;
        private bool _musicMuted;
        private bool _sfxMuted;
        private volatile bool _disposed;

        public UnityAudioBackend(
            UnityAudioHost host,
            IResourceService resources,
            IMainThreadDispatcher dispatcher)
        {
            _host = host
                ?? throw new ArgumentNullException(nameof(host));

            _resources = resources
                ?? throw new ArgumentNullException(nameof(resources));

            _dispatcher = dispatcher
                ?? throw new ArgumentNullException(nameof(dispatcher));

            _musicGate = new SemaphoreSlim(1, 1);
            _sfxPlaybacks = new List<SfxPlayback>();
            _shutdownSource = new CancellationTokenSource();

            _masterVolume = 1f;
            _musicVolume = 1f;
            _sfxVolume = 1f;
            _musicBaseVolume = 1f;
            _musicFadeFactor = 1f;
        }

        public Task PlayMusicAsync(
            string key,
            AudioPlayOptions options,
            CancellationToken cancellationToken = default)
        {
            return ExecuteWithShutdownAsync(
                operationToken =>
                    PlayMusicInternalAsync(
                        key,
                        options,
                        operationToken),
                cancellationToken);
        }

        private async Task PlayMusicInternalAsync(
            string key,
            AudioPlayOptions options,
            CancellationToken cancellationToken)
        {
            ValidateKey(key);

            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            await _musicGate.WaitAsync(
                cancellationToken);

            IResourceHandle<AudioClip> newHandle = null;

            try
            {
                newHandle =
                    await _resources.LoadAsync<AudioClip>(
                        key,
                        cancellationToken);

                AudioClip clip =
                    newHandle.Value;

                if (clip == null)
                {
                    throw new InvalidOperationException(
                        $"Audio resource '{key}' returned a null clip.");
                }

                await StopCurrentMusicAsync(
                    options.FadeDuration,
                    cancellationToken);

                cancellationToken.ThrowIfCancellationRequested();

                IResourceHandle<AudioClip> committedHandle =
                    newHandle;

                await _dispatcher.InvokeAsync(
                    () =>
                    {
                        AudioSource source =
                            _host.MusicSource;

                        _musicBaseVolume =
                            options.Volume;

                        _musicFadeFactor = 0f;

                        source.clip = clip;
                        source.loop = options.Loop;

                        ApplyMusicVolume();

                        source.Play();

                        _musicHandle =
                            committedHandle;
                    },
                    cancellationToken);

                newHandle = null;

                try
                {
                    await FadeMusicAsync(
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

                _musicGate.Release();
            }
        }

        public Task StopMusicAsync(
            float fadeDuration,
            CancellationToken cancellationToken = default)
        {
            return ExecuteWithShutdownAsync(
                operationToken =>
                    StopMusicInternalAsync(
                        fadeDuration,
                        operationToken),
                cancellationToken);
        }

        private async Task StopMusicInternalAsync(
            float fadeDuration,
            CancellationToken cancellationToken)
        {
            ValidateFadeDuration(fadeDuration);

            await _musicGate.WaitAsync(
                cancellationToken);

            try
            {
                await StopCurrentMusicAsync(
                    fadeDuration,
                    cancellationToken);
            }
            finally
            {
                _musicGate.Release();
            }
        }

        public Task PlaySfxAsync(
            string key,
            AudioPlayOptions options,
            CancellationToken cancellationToken = default)
        {
            return ExecuteWithShutdownAsync(
                operationToken =>
                    PlaySfxInternalAsync(
                        key,
                        options,
                        operationToken),
                cancellationToken);
        }

        private async Task PlaySfxInternalAsync(
            string key,
            AudioPlayOptions options,
            CancellationToken cancellationToken)
        {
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

                AudioClip clip =
                    handle.Value;

                if (clip == null)
                {
                    throw new InvalidOperationException(
                        $"Audio resource '{key}' returned a null clip.");
                }

                await _dispatcher.InvokeAsync(
                    () =>
                    {
                        source =
                            _host.CreateSfxSource();

                        source.clip = clip;
                        source.loop = false;

                        playback =
                            new SfxPlayback(
                                source,
                                handle,
                                options.Volume);

                        _sfxPlaybacks.Add(playback);

                        ApplySfxVolume(playback);

                        source.Play();
                    },
                    cancellationToken);

                handle = null;

                await WaitForPlaybackAsync(
                    source,
                    cancellationToken);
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
                            _sfxPlaybacks.Remove(playback);
                            playback.Release();
                        }
                        else
                        {
                            fallbackHandle?.Release();
                        }

                        if (source != null)
                        {
                            source.Stop();
                            _host.DestroySfxSource(source);
                        }
                    },
                    CancellationToken.None);
            }
        }

        public float GetVolume(
            AudioChannel channel)
        {
            ThrowIfDisposed();

            switch (channel)
            {
                case AudioChannel.Master:
                    return _masterVolume;

                case AudioChannel.Music:
                    return _musicVolume;

                case AudioChannel.Sfx:
                    return _sfxVolume;

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(channel),
                        channel,
                        "Unsupported audio channel.");
            }
        }

        public void SetVolume(
            AudioChannel channel,
            float volume)
        {
            ThrowIfDisposed();
            ValidateVolume(volume);

            bool changed;

            switch (channel)
            {
                case AudioChannel.Master:
                    changed = _masterVolume != volume;
                    _masterVolume = volume;
                    break;

                case AudioChannel.Music:
                    changed = _musicVolume != volume;
                    _musicVolume = volume;
                    break;

                case AudioChannel.Sfx:
                    changed = _sfxVolume != volume;
                    _sfxVolume = volume;
                    break;

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(channel),
                        channel,
                        "Unsupported audio channel.");
            }

            if (changed)
            {
                ApplyAllVolumesOnMainThread();
            }
        }

        public bool IsMuted(
            AudioChannel channel)
        {
            ThrowIfDisposed();

            switch (channel)
            {
                case AudioChannel.Master:
                    return _masterMuted;

                case AudioChannel.Music:
                    return _musicMuted;

                case AudioChannel.Sfx:
                    return _sfxMuted;

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(channel),
                        channel,
                        "Unsupported audio channel.");
            }
        }

        public void SetMuted(
            AudioChannel channel,
            bool muted)
        {
            ThrowIfDisposed();

            bool changed;

            switch (channel)
            {
                case AudioChannel.Master:
                    changed = _masterMuted != muted;
                    _masterMuted = muted;
                    break;

                case AudioChannel.Music:
                    changed = _musicMuted != muted;
                    _musicMuted = muted;
                    break;

                case AudioChannel.Sfx:
                    changed = _sfxMuted != muted;
                    _sfxMuted = muted;
                    break;

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(channel),
                        channel,
                        "Unsupported audio channel.");
            }

            if (changed)
            {
                ApplyAllVolumesOnMainThread();
            }
        }

        private async Task StopCurrentMusicAsync(
            float fadeDuration,
            CancellationToken cancellationToken)
        {
            bool isPlaying =
                await _dispatcher.InvokeAsync(
                    () => _host.MusicSource.isPlaying,
                    cancellationToken);

            if (isPlaying)
            {
                float previousFadeFactor =
                    _musicFadeFactor;

                try
                {
                    await FadeMusicAsync(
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
                            _musicFadeFactor =
                                previousFadeFactor;
                            ApplyMusicVolume();
                        },
                        CancellationToken.None);

                    throw;
                }
            }

            await _dispatcher.InvokeAsync(
                () =>
                {
                    AudioSource source =
                        _host.MusicSource;

                    source.Stop();
                    source.clip = null;

                    _musicFadeFactor = 0f;

                    ApplyMusicVolume();

                    if (_musicHandle != null)
                    {
                        _musicHandle.Release();
                        _musicHandle = null;
                    }
                },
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

                    AudioSource source =
                        _host.MusicSource;

                    source.Stop();
                    source.clip = null;

                    _musicFadeFactor = 0f;
                    _musicHandle = null;
                    committedHandle.Release();

                    ApplyMusicVolume();
                },
                CancellationToken.None);
        }

        private async Task FadeMusicAsync(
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
                        _musicFadeFactor = to;
                        ApplyMusicVolume();
                    },
                    cancellationToken);

                return;
            }

            float elapsed = 0f;

            await _dispatcher.InvokeAsync(
                () =>
                {
                    _musicFadeFactor = from;
                    ApplyMusicVolume();
                },
                cancellationToken);

            while (elapsed < duration)
            {
                cancellationToken.ThrowIfCancellationRequested();

                await _dispatcher.InvokeAsync(
                    () =>
                    {
                        elapsed += Time.unscaledDeltaTime;

                        float progress =
                            Mathf.Clamp01(
                                elapsed / duration);

                        _musicFadeFactor =
                            Mathf.Lerp(
                                from,
                                to,
                                progress);

                        ApplyMusicVolume();
                    },
                    cancellationToken);

                await Task.Yield();
            }

            await _dispatcher.InvokeAsync(
                () =>
                {
                    _musicFadeFactor = to;
                    ApplyMusicVolume();
                },
                CancellationToken.None);
        }

        private async Task WaitForPlaybackAsync(
            AudioSource source,
            CancellationToken cancellationToken)
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                bool isPlaying =
                    await _dispatcher.InvokeAsync(
                        () =>
                            source != null &&
                            source.isPlaying,
                        cancellationToken);

                if (!isPlaying)
                {
                    return;
                }

                await Task.Yield();
            }
        }

        private void ApplyAllVolumesOnMainThread()
        {
            if (_dispatcher.IsMainThread)
            {
                ApplyAllVolumes();

                return;
            }

            _dispatcher.Post(
                ApplyAllVolumes);
        }

        private async Task ExecuteWithShutdownAsync(
            Func<CancellationToken, Task> operation,
            CancellationToken cancellationToken)
        {
            ThrowIfDisposed();

            using (CancellationTokenSource operationSource =
                   CancellationTokenSource.CreateLinkedTokenSource(
                       cancellationToken,
                       _shutdownSource.Token))
            {
                await operation(operationSource.Token);
            }
        }

        private void ApplyAllVolumes()
        {
            ApplyMusicVolume();

            foreach (SfxPlayback playback in _sfxPlaybacks)
            {
                ApplySfxVolume(playback);
            }
        }

        private void ApplyMusicVolume()
        {
            _host.MusicSource.volume =
                GetEffectiveVolume(
                    AudioChannel.Music,
                    _musicBaseVolume) *
                _musicFadeFactor;
        }

        private void ApplySfxVolume(
            SfxPlayback playback)
        {
            if (playback.Source == null)
            {
                return;
            }

            playback.Source.volume =
                GetEffectiveVolume(
                    AudioChannel.Sfx,
                    playback.BaseVolume);
        }

        private float GetEffectiveVolume(
            AudioChannel channel,
            float baseVolume)
        {
            if (_masterMuted)
            {
                return 0f;
            }

            switch (channel)
            {
                case AudioChannel.Music:
                    if (_musicMuted)
                    {
                        return 0f;
                    }

                    return baseVolume *
                           _masterVolume *
                           _musicVolume;

                case AudioChannel.Sfx:
                    if (_sfxMuted)
                    {
                        return 0f;
                    }

                    return baseVolume *
                           _masterVolume *
                           _sfxVolume;

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(channel),
                        channel,
                        "Unsupported playback channel.");
            }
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

        private static void ValidateVolume(
            float volume)
        {
            if (float.IsNaN(volume) ||
                float.IsInfinity(volume) ||
                volume < 0f ||
                volume > 1f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(volume),
                    volume,
                    "Volume must be between 0 and 1.");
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
                    nameof(UnityAudioBackend));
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

            if (_dispatcher.IsMainThread)
            {
                CleanupAudioResources();
                return;
            }

            _dispatcher.Post(
                CleanupAudioResources);
        }

        private void CleanupAudioResources()
        {
            AudioSource musicSource =
                _host.MusicSource;

            musicSource.Stop();
            musicSource.clip = null;

            _musicHandle?.Release();
            _musicHandle = null;

            for (int index = _sfxPlaybacks.Count - 1;
                 index >= 0;
                 index--)
            {
                SfxPlayback playback =
                    _sfxPlaybacks[index];

                playback.Release();

                if (playback.Source != null)
                {
                    playback.Source.Stop();
                    _host.DestroySfxSource(
                        playback.Source);
                }
            }

            _sfxPlaybacks.Clear();
        }

        private sealed class SfxPlayback
        {
            private int _released;

            public AudioSource Source { get; }

            private IResourceHandle<AudioClip> Handle { get; }

            public float BaseVolume { get; }

            public SfxPlayback(
                AudioSource source,
                IResourceHandle<AudioClip> handle,
                float baseVolume)
            {
                Source = source
                    ?? throw new ArgumentNullException(nameof(source));

                Handle = handle
                    ?? throw new ArgumentNullException(nameof(handle));

                BaseVolume = baseVolume;
            }

            public void Release()
            {
                if (Interlocked.Exchange(
                        ref _released,
                        1) != 0)
                {
                    return;
                }

                Handle.Release();
            }
        }
    }
}
