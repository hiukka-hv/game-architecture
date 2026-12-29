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
    internal sealed partial class UnitySfxPlayer : IDisposable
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

            _sourcePool = new UnityAudioSourcePool(host ?? throw new ArgumentNullException(nameof(host)));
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

            var attempt = new PlayAttempt(handle);
            Exception operationFailure = null;

            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                await _dispatcher.InvokeAsync(() => StartPlayback(key, options, attempt), cancellationToken);

                using (cancellationToken.Register(CancelPlayback, attempt.Playback))
                {
                    await attempt.Playback.Completion;
                }
            }
            catch (Exception exception)
            {
                operationFailure = exception;
                throw;
            }
            finally
            {
                await CleanUpAttemptAsync(attempt, operationFailure);
            }
        }

        /// <summary>Runs on the main thread: takes a source, hands it the clip and starts it.</summary>
        private void StartPlayback(string key, SfxPlayOptions options, PlayAttempt attempt)
        {
            ThrowIfDisposed();
            AudioClip clip = attempt.Handle.Value;

            if (clip == null)
            {
                throw new InvalidOperationException($"Audio resource '{key}' returned a null clip.");
            }

            AudioSource source = _sourcePool.Rent();
            attempt.Source = source;
            var playback = new SfxPlayback(source, attempt.Handle, options.Volume);
            attempt.Playback = playback;
            attempt.Handle = null;

            source.clip = clip;
            source.loop = false;
            source.pitch = options.Pitch;
            ApplyVolume(playback);
            _playbacks.Add(playback);
            source.Play();
        }

        /// <summary>
        /// Returns the source and the resource lease after playback. When the operation already failed, a
        /// cleanup failure is reported together with it instead of replacing it.
        /// </summary>
        private async Task CleanUpAttemptAsync(PlayAttempt attempt, Exception operationFailure)
        {
            SfxPlayback playback = attempt.Playback;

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
                                ReleasePlaybackResources(_sourcePool, attempt.Source, attempt.Handle);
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
                    throw new AggregateException(
                        "SFX operation and cleanup both failed.",
                        operationFailure,
                        cleanupFailure);
                }
            }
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

        private void ApplyVolume(SfxPlayback playback)
        {
            AudioSource source = playback.Source;
            if (source == null)
            {
                return;
            }

            source.volume =
                _effectiveVolume(AudioChannel.Sfx, playback.BaseVolume);
        }

        private static void ValidateKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("Audio key cannot be null or whitespace.", nameof(key));
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(UnitySfxPlayer));
            }
        }

        // Bank ownership and playback leases are mutated only on the Unity main thread.
    }
}
