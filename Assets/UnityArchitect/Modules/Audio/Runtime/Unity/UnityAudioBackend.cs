using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Audio;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Audio
{
    internal sealed class UnityAudioBackend :
        IAudioBackend,
        IAudioSfxBank,
        IAudioSuspension,
        IDisposable
    {
        private readonly IMainThreadDispatcher _dispatcher;
        private readonly IUnityLifecycle _lifecycle;
        private readonly UnityMusicPlayer _musicPlayer;
        private readonly UnitySfxPlayer _sfxPlayer;
        private readonly CancellationTokenSource _shutdownSource;
        private readonly CancellationToken _shutdownToken;

        private float _masterVolume = 1f;
        private float _musicVolume = 1f;
        private float _sfxVolume = 1f;
        private bool _masterMuted;
        private bool _musicMuted;
        private bool _sfxMuted;
        private volatile bool _disposed;
        private bool _cleanedUp;
        private int _suspensionCount;

        public bool IsSuspended => Volatile.Read(ref _suspensionCount) > 0;

        public Task PreloadSfxAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            return _sfxPlayer.PreloadAsync(key, cancellationToken);
        }

        public void ReleasePreloadedSfx(string key)
        {
            if (_disposed)
            {
                return;
            }

            _sfxPlayer.ReleasePreloaded(key);
        }

        /// <remarks>Pauses every AudioSource through AudioListener.pause; main thread only.</remarks>
        public IDisposable AcquireSuspension()
        {
            ThrowIfDisposed();

            if (!_dispatcher.IsMainThread)
            {
                throw new InvalidOperationException(
                    "Audio suspension must be acquired on the Unity main thread.");
            }

            if (Interlocked.Increment(ref _suspensionCount) == 1)
            {
                AudioListener.pause = true;
            }

            return new SuspensionHandle(this);
        }

        private void ReleaseSuspension()
        {
            if (Interlocked.Decrement(ref _suspensionCount) != 0)
            {
                return;
            }

            if (_dispatcher.IsMainThread)
            {
                AudioListener.pause = false;
                return;
            }

            _dispatcher.Post(() =>
            {
                if (Volatile.Read(ref _suspensionCount) == 0)
                {
                    AudioListener.pause = false;
                }
            });
        }

        private sealed class SuspensionHandle : IDisposable
        {
            private UnityAudioBackend _owner;

            public SuspensionHandle(UnityAudioBackend owner)
            {
                _owner = owner;
            }

            public void Dispose()
            {
                Interlocked.Exchange(ref _owner, null)?.ReleaseSuspension();
            }
        }

        public UnityAudioBackend(
            UnityAudioHost host,
            IResourceService resources,
            IMainThreadDispatcher dispatcher,
            IUnityLifecycle lifecycle)
        {
            if (host == null)
            {
                throw new ArgumentNullException(nameof(host));
            }

            if (resources == null)
            {
                throw new ArgumentNullException(nameof(resources));
            }

            _dispatcher = dispatcher
                ?? throw new ArgumentNullException(nameof(dispatcher));
            _lifecycle = lifecycle
                ?? throw new ArgumentNullException(nameof(lifecycle));

            _shutdownSource = new CancellationTokenSource();
            _shutdownToken = _shutdownSource.Token;

            _musicPlayer =
                new UnityMusicPlayer(
                    host.MusicSource,
                    resources,
                    dispatcher,
                    GetEffectiveVolume);

            try
            {
                _sfxPlayer =
                    new UnitySfxPlayer(
                        host,
                        resources,
                        dispatcher,
                        GetEffectiveVolume);
            }
            catch
            {
                _musicPlayer.Dispose();
                _shutdownSource.Dispose();
                throw;
            }

            _lifecycle.Updated += OnUpdated;
        }

        public Task PlayMusicAsync(
            string key,
            MusicPlayOptions options,
            CancellationToken cancellationToken = default)
        {
            return PlayMusicWithShutdownAsync(
                key,
                options,
                cancellationToken);
        }

        public Task StopMusicAsync(
            float fadeDuration,
            CancellationToken cancellationToken = default)
        {
            return StopMusicWithShutdownAsync(
                fadeDuration,
                cancellationToken);
        }

        public Task PlaySfxAsync(
            string key,
            SfxPlayOptions options,
            CancellationToken cancellationToken = default)
        {
            return PlaySfxWithShutdownAsync(
                key,
                options,
                cancellationToken);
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
                    throw CreateUnsupportedChannelException(channel);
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
                    throw CreateUnsupportedChannelException(channel);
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
                    throw CreateUnsupportedChannelException(channel);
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
                    throw CreateUnsupportedChannelException(channel);
            }

            if (changed)
            {
                ApplyAllVolumesOnMainThread();
            }
        }

        private async Task PlayMusicWithShutdownAsync(
            string key,
            MusicPlayOptions options,
            CancellationToken cancellationToken)
        {
            ThrowIfDisposed();

            using (CancellationTokenSource operationSource =
                   CancellationTokenSource.CreateLinkedTokenSource(
                       cancellationToken,
                       _shutdownToken))
            {
                await _musicPlayer.PlayAsync(
                    key,
                    options,
                    operationSource.Token);
            }
        }

        private async Task StopMusicWithShutdownAsync(
            float fadeDuration,
            CancellationToken cancellationToken)
        {
            ThrowIfDisposed();

            using (CancellationTokenSource operationSource =
                   CancellationTokenSource.CreateLinkedTokenSource(
                       cancellationToken,
                       _shutdownToken))
            {
                await _musicPlayer.StopAsync(
                    fadeDuration,
                    operationSource.Token);
            }
        }

        private async Task PlaySfxWithShutdownAsync(
            string key,
            SfxPlayOptions options,
            CancellationToken cancellationToken)
        {
            ThrowIfDisposed();

            using (CancellationTokenSource operationSource =
                   CancellationTokenSource.CreateLinkedTokenSource(
                       cancellationToken,
                       _shutdownToken))
            {
                await _sfxPlayer.PlayAsync(
                    key,
                    options,
                    operationSource.Token);
            }
        }

        private void OnUpdated()
        {
            if (_disposed)
            {
                return;
            }

            _musicPlayer.Tick(Time.unscaledDeltaTime);
            _sfxPlayer.Tick();
        }

        private void ApplyAllVolumesOnMainThread()
        {
            if (_dispatcher.IsMainThread)
            {
                ApplyAllVolumes();
                return;
            }

            _dispatcher.Post(ApplyAllVolumes);
        }

        private void ApplyAllVolumes()
        {
            if (_disposed)
            {
                return;
            }

            _musicPlayer.ApplyVolume();
            _sfxPlayer.ApplyVolumes();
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
                    return _musicMuted
                        ? 0f
                        : baseVolume *
                          _masterVolume *
                          _musicVolume;
                case AudioChannel.Sfx:
                    return _sfxMuted
                        ? 0f
                        : baseVolume *
                          _masterVolume *
                          _sfxVolume;
                default:
                    throw CreateUnsupportedChannelException(channel);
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

            _dispatcher.Post(CleanupAudioResources);
        }

        private void CleanupAudioResources()
        {
            if (_cleanedUp)
            {
                return;
            }

            _cleanedUp = true;
            _lifecycle.Updated -= OnUpdated;

            // Never leave the whole application silent after audio shuts down.
            if (Interlocked.Exchange(ref _suspensionCount, 0) > 0)
            {
                AudioListener.pause = false;
            }

            List<Exception> exceptions = null;

            try
            {
                _musicPlayer.Dispose();
            }
            catch (Exception exception)
            {
                AddException(ref exceptions, exception);
            }

            try
            {
                _sfxPlayer.Dispose();
            }
            catch (Exception exception)
            {
                AddException(ref exceptions, exception);
            }

            if (exceptions != null)
            {
                throw new AggregateException(
                    "Unity audio cleanup failed.",
                    exceptions);
            }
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

        private static ArgumentOutOfRangeException
            CreateUnsupportedChannelException(
                AudioChannel channel)
        {
            return new ArgumentOutOfRangeException(
                nameof(channel),
                channel,
                "Unsupported audio channel.");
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

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(UnityAudioBackend));
            }
        }
    }
}
