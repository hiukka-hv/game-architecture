using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using UnityEngine;
using UnityArchitect.Systems.Audio;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Audio
{
    internal sealed partial class UnitySfxPlayer
    {
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            List<Exception> exceptions = null;
            ReleasePlaybacks(ref exceptions);
            ReleaseResidents(ref exceptions);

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
                throw new AggregateException("Unity SFX cleanup failed.", exceptions);
            }
        }

        private void ReleasePlaybacks(ref List<Exception> exceptions)
        {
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
        }

        private void ReleaseResidents(ref List<Exception> exceptions)
        {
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
        }

        private void CleanupPlayback(SfxPlayback playback)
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

        private static void AddException(ref List<Exception> exceptions, Exception exception)
        {
            if (exceptions == null)
            {
                exceptions = new List<Exception>();
            }

            exceptions.Add(exception);
        }

        private static void CancelPlayback(object state)
        {
            ((SfxPlayback)state).Cancel();
        }
    }
}
