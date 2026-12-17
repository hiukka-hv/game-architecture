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
using static UnityArchitect.Core.Async.ExceptionCollector;

namespace UnityArchitect.Platforms.Unity.Audio
{
    internal sealed partial class UnityAudioBackend :
        IAudioBackend,
        IAudioSfxBank,
        IAudioSuspension,
        IDisposable
    {
        private readonly IMainThreadDispatcher _dispatcher;
        private readonly IUnityLifecycle _lifecycle;
        private UnityMusicPlayer _musicPlayer;
        private UnitySfxPlayer _sfxPlayer;
        private readonly CancellationTokenSource _shutdownSource;
        private readonly CancellationToken _shutdownToken;

        private float _masterVolume = 1f;
        private float _musicVolume = 1f;
        private float _sfxVolume = 1f;
        private bool _masterMuted;
        private bool _musicMuted;
        private bool _sfxMuted;
        private bool _volumeUpdatePending;
        private volatile bool _disposed;
        private bool _shutdownCancellationCompleted;
        private bool _cleanupQueued;
        private bool _cleanupStarted;
        private readonly object _stateLock = new object();
        private int _suspensionCount;
        private bool _ownsSuspensionPause;
        private bool _previousListenerPause;

        public string CurrentMusicKey => _disposed ? null : _musicPlayer.CurrentKey;

        public bool IsSuspended => Volatile.Read(ref _suspensionCount) > 0;

        public Task PreloadSfxAsync(string key, CancellationToken cancellationToken = default)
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

        public UnityAudioBackend(
            UnityAudioHost host,
            IResourceService resources,
            IMainThreadDispatcher dispatcher,
            IUnityLifecycle lifecycle)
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
                CreatePlayers(host, resources, dispatcher, ref subscriptionAttempted);
            }
            catch (Exception initializationFailure)
            {
                RollbackInitialization(initializationFailure, subscriptionAttempted);
                throw;
            }
        }

        private void CreatePlayers(
            UnityAudioHost host,
            IResourceService resources,
            IMainThreadDispatcher dispatcher,
            ref bool subscriptionAttempted)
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

        /// <summary>Undoes a partial construction; throws an aggregate only when the rollback itself fails.</summary>
        private void RollbackInitialization(Exception initializationFailure, bool subscriptionAttempted)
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
        }

        public Task PlayMusicAsync(string key, MusicPlayOptions options, CancellationToken cancellationToken = default)
        {
            return PlayMusicWithShutdownAsync(key, options, cancellationToken);
        }

        public Task StopMusicAsync(float fadeDuration, CancellationToken cancellationToken = default)
        {
            return StopMusicWithShutdownAsync(null, fadeDuration, cancellationToken);
        }

        public Task StopMusicAsync(string key, float fadeDuration, CancellationToken cancellationToken = default)
        {
            return StopMusicWithShutdownAsync(key, fadeDuration, cancellationToken);
        }

        public Task PlaySfxAsync(string key, SfxPlayOptions options, CancellationToken cancellationToken = default)
        {
            return PlaySfxWithShutdownAsync(key, options, cancellationToken);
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

        private async Task StopMusicWithShutdownAsync(string key, float fadeDuration,
            CancellationToken cancellationToken)
        {
            using (CancellationTokenSource operationSource = CreateOperationSource(cancellationToken))
            {
                await _musicPlayer.StopAsync(key, fadeDuration, operationSource.Token);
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
            lock (_stateLock)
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

        public void Dispose()
        {
            bool requestShutdown;
            lock (_stateLock)
            {
                requestShutdown = !_disposed;
                if (requestShutdown)
                {
                    _disposed = true;
                    _volumeUpdatePending = false;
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
                    lock (_stateLock)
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

            lock (_stateLock)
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
                lock (_stateLock)
                {
                    _cleanupQueued = false;
                }

                throw;
            }
        }

        private void CleanupAudioResources()
        {
            lock (_stateLock)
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
            lock (_stateLock)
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

        private static ArgumentOutOfRangeException
            CreateUnsupportedChannelException(AudioChannel channel)
        {
            return new ArgumentOutOfRangeException(nameof(channel), channel, "Unsupported audio channel.");
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(UnityAudioBackend));
            }
        }
    }
}
