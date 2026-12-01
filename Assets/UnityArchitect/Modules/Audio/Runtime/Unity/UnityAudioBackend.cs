using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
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
        private bool _shutdownCancellationCompleted;
        private bool _cleanupQueued;
        private bool _cleanupStarted;
        private readonly object _suspensionLock = new object();
        private int _suspensionCount;
        private bool _ownsSuspensionPause;
        private bool _previousListenerPause;

        public bool IsSuspended => Volatile.Read(ref _suspensionCount) > 0;

        public Task PreloadSfxAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            return PreloadSfxWithShutdownAsync(key, cancellationToken);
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

            lock (_suspensionLock)
            {
                ThrowIfDisposed();

                if (!_ownsSuspensionPause)
                {
                    _previousListenerPause = AudioListener.pause;
                    AudioListener.pause = true;
                    _ownsSuspensionPause = true;
                }

                Volatile.Write(ref _suspensionCount, _suspensionCount + 1);
                return new SuspensionHandle(this);
            }
        }

        private void ReleaseSuspension()
        {
            lock (_suspensionLock)
            {
                if (_disposed || _suspensionCount == 0)
                {
                    return;
                }

                Volatile.Write(ref _suspensionCount, _suspensionCount - 1);
                if (_suspensionCount != 0)
                {
                    return;
                }

                if (_dispatcher.IsMainThread)
                {
                    RestoreListenerPause();
                    return;
                }
            }

            _dispatcher.Post(ResumeIfUnsuspended);
        }

        private void ResumeIfUnsuspended()
        {
            lock (_suspensionLock)
            {
                if (!_disposed && _suspensionCount == 0)
                {
                    RestoreListenerPause();
                }
            }
        }

        // Ownership remains until the main-thread restore, even with no active handles.
        private void RestoreListenerPause()
        {
            if (!_ownsSuspensionPause)
            {
                return;
            }

            AudioListener.pause = _previousListenerPause;
            _ownsSuspensionPause = false;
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

        public UnityAudioBackend(UnityAudioHost host, IResourceService resources, IMainThreadDispatcher dispatcher, IUnityLifecycle lifecycle)
        {
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _lifecycle = lifecycle ?? throw new ArgumentNullException(nameof(lifecycle));

            if (!_dispatcher.IsMainThread)
            {
                throw new InvalidOperationException("Audio backend initialization requires the Unity main thread.");
            }

            if (host == null)
            {
                throw new ArgumentNullException(nameof(host));
            }

            if (resources == null)
            {
                throw new ArgumentNullException(nameof(resources));
            }

            _shutdownSource = new CancellationTokenSource();
            _shutdownToken = _shutdownSource.Token;
            bool subscriptionAttempted = false;

            try
            {
                host.Initialize();
                AudioSource musicSource = host.MusicSource;
                if (musicSource == null)
                {
                    throw new InvalidOperationException("The audio host has no valid music source.");
                }

                _musicPlayer = new UnityMusicPlayer(musicSource, resources, dispatcher, GetEffectiveVolume);
                _sfxPlayer = new UnitySfxPlayer(host, resources, dispatcher, GetEffectiveVolume);
                subscriptionAttempted = true;
                _lifecycle.Updated += OnUpdated;
            }
            catch (Exception initializationFailure)
            {
                _disposed = true;
                List<Exception> exceptions = null;
                if (subscriptionAttempted)
                {
                    TryCleanup(() => _lifecycle.Updated -= OnUpdated, ref exceptions);
                }

                if (_sfxPlayer != null)
                {
                    TryCleanup(_sfxPlayer.Dispose, ref exceptions);
                }

                if (_musicPlayer != null)
                {
                    TryCleanup(_musicPlayer.Dispose, ref exceptions);
                }

                TryCleanup(_shutdownSource.Dispose, ref exceptions);
                if (exceptions != null)
                {
                    exceptions.Insert(0, initializationFailure);
                    throw new AggregateException("Unity audio initialization and rollback failed.", exceptions);
                }

                throw;
            }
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

        private async Task PreloadSfxWithShutdownAsync(string key, CancellationToken cancellationToken)
        {
            using (CancellationTokenSource operationSource = CreateOperationSource(cancellationToken))
            {
                await _sfxPlayer.PreloadAsync(key, operationSource.Token);
            }
        }

        private async Task PlayMusicWithShutdownAsync(string key, MusicPlayOptions options, CancellationToken cancellationToken)
        {
            using (CancellationTokenSource operationSource = CreateOperationSource(cancellationToken))
            {
                await _musicPlayer.PlayAsync(key, options, operationSource.Token);
            }
        }

        private async Task StopMusicWithShutdownAsync(float fadeDuration, CancellationToken cancellationToken)
        {
            using (CancellationTokenSource operationSource = CreateOperationSource(cancellationToken))
            {
                await _musicPlayer.StopAsync(fadeDuration, operationSource.Token);
            }
        }

        private async Task PlaySfxWithShutdownAsync(string key, SfxPlayOptions options, CancellationToken cancellationToken)
        {
            using (CancellationTokenSource operationSource = CreateOperationSource(cancellationToken))
            {
                await _sfxPlayer.PlayAsync(key, options, operationSource.Token);
            }
        }

        private CancellationTokenSource CreateOperationSource(CancellationToken cancellationToken)
        {
            lock (_suspensionLock)
            {
                ThrowIfDisposed();
                return CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _shutdownToken);
            }
        }

        private void OnUpdated()
        {
            if (_disposed)
            {
                return;
            }

            Exception musicFailure = null;
            try
            {
                _musicPlayer.Tick(Time.unscaledDeltaTime);
            }
            catch (Exception exception)
            {
                musicFailure = exception;
            }

            try
            {
                _sfxPlayer.Tick();
            }
            catch (Exception sfxFailure)
            {
                if (musicFailure != null)
                {
                    throw new AggregateException("Unity audio update failed.", musicFailure, sfxFailure);
                }

                throw;
            }

            if (musicFailure != null)
            {
                ExceptionDispatchInfo.Capture(musicFailure).Throw();
            }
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

            Exception musicFailure = null;
            try
            {
                _musicPlayer.ApplyVolume();
            }
            catch (Exception exception)
            {
                musicFailure = exception;
            }

            try
            {
                _sfxPlayer.ApplyVolumes();
            }
            catch (Exception sfxFailure)
            {
                if (musicFailure != null)
                {
                    throw new AggregateException("Unity audio volume update failed.", musicFailure, sfxFailure);
                }

                throw;
            }

            if (musicFailure != null)
            {
                ExceptionDispatchInfo.Capture(musicFailure).Throw();
            }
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
            bool requestShutdown;
            lock (_suspensionLock)
            {
                requestShutdown = !_disposed;
                if (requestShutdown)
                {
                    _disposed = true;
                    Volatile.Write(ref _suspensionCount, 0);
                }
                else if (!_shutdownCancellationCompleted || _cleanupStarted)
                {
                    return;
                }
            }

            List<Exception> exceptions = null;
            if (requestShutdown)
            {
                try
                {
                    _shutdownSource.Cancel();
                }
                catch (Exception exception)
                {
                    AddException(ref exceptions, exception);
                }
                finally
                {
                    lock (_suspensionLock)
                    {
                        _shutdownCancellationCompleted = true;
                    }
                }
            }

            TryCleanup(RequestCleanup, ref exceptions);
            ThrowCleanupFailures(exceptions);
        }

        private void RequestCleanup()
        {
            if (_dispatcher.IsMainThread)
            {
                CleanupAudioResources();
                return;
            }

            lock (_suspensionLock)
            {
                if (_cleanupStarted || _cleanupQueued)
                {
                    return;
                }

                _cleanupQueued = true;
            }

            try
            {
                _dispatcher.Post(CleanupAudioResources);
            }
            catch
            {
                lock (_suspensionLock)
                {
                    _cleanupQueued = false;
                }

                throw;
            }
        }

        private void CleanupAudioResources()
        {
            lock (_suspensionLock)
            {
                if (_cleanupStarted)
                {
                    return;
                }

                _cleanupStarted = true;
                _cleanupQueued = false;
            }

            // Each step is attempted independently; a failed release is not retried.
            List<Exception> exceptions = null;
            TryCleanup(() => _lifecycle.Updated -= OnUpdated, ref exceptions);
            TryCleanup(_musicPlayer.Dispose, ref exceptions);
            TryCleanup(_sfxPlayer.Dispose, ref exceptions);
            TryCleanup(RestoreListenerPauseAfterShutdown, ref exceptions);
            TryCleanup(_shutdownSource.Dispose, ref exceptions);
            ThrowCleanupFailures(exceptions);
        }

        private void RestoreListenerPauseAfterShutdown()
        {
            lock (_suspensionLock)
            {
                RestoreListenerPause();
            }
        }

        private static void TryCleanup(Action cleanup, ref List<Exception> exceptions)
        {
            try
            {
                cleanup();
            }
            catch (Exception exception)
            {
                AddException(ref exceptions, exception);
            }
        }

        private static void ThrowCleanupFailures(List<Exception> exceptions)
        {
            if (exceptions != null)
            {
                throw new AggregateException("Unity audio cleanup failed.", exceptions);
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
