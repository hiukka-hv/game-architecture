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
    internal sealed partial class UnitySfxPlayer
    {
        private sealed class SfxPlayback
        {
            private readonly TaskCompletionSource<bool> _completion;
            private IResourceHandle<AudioClip> _handle;
            private int _cleanupStarted;
            private volatile bool _cleanupCompleted;
            private ExceptionDispatchInfo _cleanupFailure;

            public AudioSource Source { get; private set; }

            public float BaseVolume { get; }

            public Task Completion => _completion.Task;

            public bool IsCompleted => _completion.Task.IsCompleted;
            public bool IsCleanupCompleted => _cleanupCompleted;

            public SfxPlayback(AudioSource source, IResourceHandle<AudioClip> handle, float baseVolume)
            {
                Source = source
                    ?? throw new ArgumentNullException(nameof(source));
                _handle = handle
                    ?? throw new ArgumentNullException(nameof(handle));
                BaseVolume = baseVolume;
                _completion =
                    new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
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
                _completion.TrySetException(new ObjectDisposedException(nameof(UnitySfxPlayer)));
            }

            public void Fail(Exception exception)
            {
                _completion.TrySetException(exception ?? throw new ArgumentNullException(nameof(exception)));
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
    }
}
