using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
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
        private readonly Dictionary<string, ResidentSfxClip> _resident = new Dictionary<string, ResidentSfxClip>(StringComparer.Ordinal);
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

        public async Task PlayAsync(string key, SfxPlayOptions options, CancellationToken cancellationToken)
        {
            ThrowIfDisposed();
            ValidateKey(key);

            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            // Each borrow retains the resource until playback cleanup returns its lease.
            IResourceHandle<AudioClip> handle = await TryBorrowResidentAsync(key, cancellationToken)
                ?? await _resources.LoadAsync<AudioClip>(key, cancellationToken);

            AudioSource source = null;
            SfxPlayback playback = null;
            Exception operationFailure = null;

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
                            throw new InvalidOperationException($"Audio resource '{key}' returned a null clip.");
                        }

                        source = _sourcePool.Rent();
                        playback = new SfxPlayback(source, handle, options.Volume);
                        handle = null;

                        source.clip = clip;
                        source.loop = false;
                        ApplyVolume(playback);
                        _playbacks.Add(playback);
                        source.Play();
                    },
                    cancellationToken);

                using (cancellationToken.Register(CancelPlayback, playback))
                {
                    await playback.Completion;
                }
            }
            catch (Exception exception)
            {
                operationFailure = exception;
                throw;
            }
            finally
            {
                try
                {
                    if (playback == null || !playback.IsCleanupCompleted)
                    {
                        await _dispatcher.InvokeAsync(
                            () =>
                            {
                                if (playback != null)
                                {
                                    CleanupPlayback(playback);
                                }
                                else
                                {
                                    ReleasePlaybackResources(_sourcePool, source, handle);
                                }
                            },
                            CancellationToken.None);
                    }

                    playback?.ThrowIfCleanupFailed();
                }
                catch (Exception cleanupFailure)
                {
                    if (operationFailure == null)
                    {
                        throw;
                    }

                    if (!ReferenceEquals(operationFailure, cleanupFailure))
                    {
                        throw new AggregateException("SFX operation and cleanup both failed.", operationFailure, cleanupFailure);
                    }
                }
            }
        }

        public async Task PreloadAsync(string key, CancellationToken cancellationToken)
        {
            ThrowIfDisposed();
            ValidateKey(key);

            bool alreadyResident = await _dispatcher.InvokeAsync(
                () =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    ThrowIfDisposed();
                    return _resident.ContainsKey(key);
                },
                cancellationToken);
            if (alreadyResident)
            {
                return;
            }

            IResourceHandle<AudioClip> handle = await _resources.LoadAsync<AudioClip>(key, cancellationToken);
            bool kept = false;
            Exception operationFailure = null;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                await _dispatcher.InvokeAsync(
                    () =>
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        ThrowIfDisposed();
                        if (_resident.ContainsKey(key))
                        {
                            return;
                        }

                        if (handle.Value == null)
                        {
                            throw new InvalidOperationException($"Audio resource '{key}' returned a null clip.");
                        }

                        // The bank owns the handle once the entry has been committed.
                        _resident.Add(key, new ResidentSfxClip(handle));
                        kept = true;
                    },
                    cancellationToken);
            }
            catch (Exception exception)
            {
                operationFailure = exception;
                throw;
            }
            finally
            {
                if (!kept)
                {
                    try
                    {
                        await _dispatcher.InvokeAsync(handle.Release, CancellationToken.None);
                    }
                    catch (Exception cleanupFailure) when (operationFailure != null)
                    {
                        throw new AggregateException("SFX preload and cleanup both failed.", operationFailure, cleanupFailure);
                    }
                }
            }
        }

        public void ReleasePreloaded(string key)
        {
            ValidateKey(key);
            _dispatcher.Post(
                () =>
                {
                    if (_resident.TryGetValue(key, out ResidentSfxClip resident))
                    {
                        _resident.Remove(key);
                        resident.ReleaseBankOwnership();
                    }
                });
        }

        private Task<IResourceHandle<AudioClip>> TryBorrowResidentAsync(
            string key,
            CancellationToken cancellationToken)
        {
            return _dispatcher.InvokeAsync<IResourceHandle<AudioClip>>(
                () =>
                {
                    ThrowIfDisposed();
                    return _resident.TryGetValue(key, out ResidentSfxClip resident) ? resident.Borrow() : null;
                },
                cancellationToken);
        }

        public void Tick()
        {
            if (_disposed)
            {
                return;
            }

            bool listenerPaused = AudioListener.pause;
            for (int index = _playbacks.Count - 1; index >= 0; index--)
            {
                SfxPlayback playback = _playbacks[index];

                if (ShouldKeepPlayback(playback, listenerPaused))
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

        private static bool ShouldKeepPlayback(SfxPlayback playback, bool listenerPaused)
        {
            if (playback.IsCompleted)
            {
                return false;
            }

            AudioSource source = playback.Source;
            if (source == null || !source.isActiveAndEnabled || source.clip == null)
            {
                return false;
            }

            return (listenerPaused && !source.ignoreListenerPause) || source.isPlaying;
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

            foreach (ResidentSfxClip resident in _resident.Values)
            {
                try
                {
                    resident.ReleaseBankOwnership();
                }
                catch (Exception exception)
                {
                    AddException(ref exceptions, exception);
                }
            }

            _resident.Clear();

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

        private static void ReleasePlaybackResources(UnityAudioSourcePool sourcePool, AudioSource source, IResourceHandle<AudioClip> handle)
        {
            Exception sourceFailure = null;
            try
            {
                sourcePool.Return(source);
            }
            catch (Exception exception)
            {
                sourceFailure = exception;
            }

            try
            {
                handle?.Release();
            }
            catch (Exception resourceFailure)
            {
                if (sourceFailure != null)
                {
                    throw new AggregateException("SFX source and resource cleanup both failed.", sourceFailure, resourceFailure);
                }

                throw;
            }

            if (sourceFailure != null)
            {
                ExceptionDispatchInfo.Capture(sourceFailure).Throw();
            }
        }

        private void ApplyVolume(SfxPlayback playback)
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
            private int _cleanupStarted;
            private volatile bool _cleanupCompleted;
            private ExceptionDispatchInfo _cleanupFailure;

            public AudioSource Source { get; private set; }

            public float BaseVolume { get; }

            public Task Completion =>
                _completion.Task;

            public bool IsCompleted => _completion.Task.IsCompleted;
            public bool IsCleanupCompleted => _cleanupCompleted;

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

            public void Release(UnityAudioSourcePool sourcePool)
            {
                if (Interlocked.Exchange(ref _cleanupStarted, 1) != 0)
                {
                    return;
                }

                AudioSource source = Source;
                IResourceHandle<AudioClip> handle = _handle;
                Source = null;
                _handle = null;

                try
                {
                    ReleasePlaybackResources(sourcePool, source, handle);
                }
                catch (Exception exception)
                {
                    _cleanupFailure = ExceptionDispatchInfo.Capture(exception);
                    throw;
                }
                finally
                {
                    _cleanupCompleted = true;
                }
            }

            public void ThrowIfCleanupFailed()
            {
                if (_cleanupCompleted)
                {
                    _cleanupFailure?.Throw();
                }
            }
        }

        // Bank ownership and playback leases are mutated only on the Unity main thread.
        private sealed class ResidentSfxClip
        {
            private readonly IResourceHandle<AudioClip> _handle;
            private bool _bankOwned = true;
            private int _borrowCount;
            private bool _released;

            public ResidentSfxClip(IResourceHandle<AudioClip> handle)
            {
                _handle = handle ?? throw new ArgumentNullException(nameof(handle));
            }

            public string Key => _handle.Key;
            public Type ResourceType => _handle.ResourceType;
            public AudioClip Value => _handle.Value;

            public IResourceHandle<AudioClip> Borrow()
            {
                if (!_bankOwned)
                {
                    throw new InvalidOperationException("A retired SFX clip cannot be borrowed.");
                }

                BorrowedClipHandle lease = new BorrowedClipHandle(this);
                _borrowCount++;
                return lease;
            }

            public void ReleaseBankOwnership()
            {
                if (!_bankOwned)
                {
                    return;
                }

                _bankOwned = false;
                ReleaseIfUnowned();
            }

            public void ReleaseBorrow()
            {
                _borrowCount--;
                ReleaseIfUnowned();
            }

            private void ReleaseIfUnowned()
            {
                if (_bankOwned || _borrowCount != 0 || _released)
                {
                    return;
                }

                _released = true;
                _handle.Release();
            }
        }

        private sealed class BorrowedClipHandle : IResourceHandle<AudioClip>
        {
            private readonly ResidentSfxClip _resident;
            private bool _released;

            public BorrowedClipHandle(ResidentSfxClip resident)
            {
                _resident = resident;
            }

            public string Key => _resident.Key;
            public Type ResourceType => _resident.ResourceType;
            public bool IsReleased => _released;
            public AudioClip Value => IsReleased ? null : _resident.Value;
            object IResourceHandle.Value => Value;

            public void Release()
            {
                if (_released)
                {
                    return;
                }

                _released = true;
                _resident.ReleaseBorrow();
            }

            public void Dispose()
            {
                Release();
            }
        }
    }
}
