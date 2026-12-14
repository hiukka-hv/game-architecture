using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Audio;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Audio
{
    internal sealed partial class UnityAudioBackend
    {
        /// <remarks>Pauses every AudioSource through AudioListener.pause; main thread only.</remarks>
        public IDisposable AcquireSuspension()
        {
            ThrowIfDisposed();

            if (!_dispatcher.IsMainThread)
            {
                throw new InvalidOperationException("Audio suspension must be acquired on the Unity main thread.");
            }

            lock (_stateLock)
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
            lock (_stateLock)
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
            lock (_stateLock)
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
    }
}
