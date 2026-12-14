using System;
using System.Runtime.ExceptionServices;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Audio;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Audio
{
    internal sealed partial class UnityAudioBackend
    {
        public float GetVolume(AudioChannel channel)
        {
            lock (_stateLock)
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
        }

        public void SetVolume(AudioChannel channel, float volume)
        {
            lock (_stateLock)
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

                _volumeUpdatePending |= changed;
                if (!_volumeUpdatePending)
                {
                    return;
                }
            }

            ApplyPendingVolumesOnMainThread();
        }

        public bool IsMuted(AudioChannel channel)
        {
            lock (_stateLock)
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
        }

        public void SetMuted(AudioChannel channel, bool muted)
        {
            lock (_stateLock)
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

                _volumeUpdatePending |= changed;
                if (!_volumeUpdatePending)
                {
                    return;
                }
            }

            ApplyPendingVolumesOnMainThread();
        }

        private void ApplyPendingVolumesOnMainThread()
        {
            if (_dispatcher.IsMainThread)
            {
                ApplyPendingVolumes();
                return;
            }

            _dispatcher.Post(ApplyPendingVolumes);
        }

        private void ApplyPendingVolumes()
        {
            lock (_stateLock)
            {
                if (_disposed || !_volumeUpdatePending)
                {
                    return;
                }

                // Claim this update before applying; concurrent setters can leave another pending.
                _volumeUpdatePending = false;
            }

            try
            {
                ApplyAllVolumes();
            }
            catch
            {
                lock (_stateLock)
                {
                    if (!_disposed)
                    {
                        _volumeUpdatePending = true;
                    }
                }

                throw;
            }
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

        private float GetEffectiveVolume(AudioChannel channel, float baseVolume)
        {
            lock (_stateLock)
            {
                if (_masterMuted)
                {
                    return 0f;
                }

                switch (channel)
                {
                    case AudioChannel.Music:
                        return _musicMuted ? 0f : baseVolume * _masterVolume * _musicVolume;
                    case AudioChannel.Sfx:
                        return _sfxMuted ? 0f : baseVolume * _masterVolume * _sfxVolume;
                    default:
                        throw CreateUnsupportedChannelException(channel);
                }
            }
        }

        private static void ValidateVolume(float volume)
        {
            if (float.IsNaN(volume) ||
                float.IsInfinity(volume) ||
                volume < 0f ||
                volume > 1f)
            {
                throw new ArgumentOutOfRangeException(nameof(volume), volume, "Volume must be between 0 and 1.");
            }
        }
    }
}
