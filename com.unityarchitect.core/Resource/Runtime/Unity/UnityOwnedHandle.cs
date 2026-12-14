using System;
using System.Threading;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Resource
{
    /// <summary>
    /// Release-once ownership shared by the Addressables handle wrappers. Release runs on the main
    /// thread: inline when already there, otherwise posted to the dispatcher.
    /// </summary>
    internal abstract class UnityOwnedHandle : IDisposable
    {
        private readonly IMainThreadDispatcher _dispatcher;
        private int _releaseState;

        protected UnityOwnedHandle(string key, IMainThreadDispatcher dispatcher)
        {
            Key = UnityResourceOperations.RequireKey(key);
            _dispatcher = dispatcher
                ?? throw new ArgumentNullException(nameof(dispatcher));
        }

        public string Key { get; }

        public bool IsReleased =>
            Volatile.Read(ref _releaseState) != 0;

        public void Release()
        {
            if (Interlocked.Exchange(ref _releaseState, 1) != 0)
            {
                return;
            }

            if (_dispatcher.IsMainThread)
            {
                ReleaseOnMainThread();
                return;
            }

            try
            {
                _dispatcher.Post(ReleaseOnMainThread);
            }
            catch
            {
                Volatile.Write(ref _releaseState, 0);
                throw;
            }
        }

        public void Dispose()
        {
            Release();
        }

        /// <summary>Releases the underlying operation. Called at most once, on the main thread.</summary>
        protected abstract void ReleaseOnMainThread();

        protected void ThrowIfReleased(string description)
        {
            if (IsReleased)
            {
                throw new ObjectDisposedException(
                    GetType().FullName,
                    $"{description} '{Key}' has already been released.");
            }
        }
    }
}
