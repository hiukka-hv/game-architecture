using System;
using System.Threading;

namespace UnityArchitect.Systems.Presentation
{
    /// <summary>
    /// Lets one asynchronous interaction run at a time; later attempts are refused until the lease is disposed.
    /// </summary>
    public sealed class AsyncInteractionGate : IDisposable
    {
        private readonly object _syncRoot = new object();
        private bool _isDisposed;
        private bool _isEntered;

        public bool IsDisposed
        {
            get
            {
                lock (_syncRoot)
                {
                    return _isDisposed;
                }
            }
        }

        public bool IsEntered
        {
            get
            {
                lock (_syncRoot)
                {
                    return _isEntered;
                }
            }
        }

        public bool TryEnter(out IDisposable lease)
        {
            lock (_syncRoot)
            {
                if (_isDisposed || _isEntered)
                {
                    lease = null;
                    return false;
                }

                _isEntered = true;
                lease = new Lease(this);
                return true;
            }
        }

        public void Dispose()
        {
            lock (_syncRoot)
            {
                if (_isDisposed)
                {
                    return;
                }

                _isDisposed = true;
                _isEntered = false;
            }
        }

        private void Release()
        {
            lock (_syncRoot)
            {
                if (_isDisposed || !_isEntered)
                {
                    return;
                }

                _isEntered = false;
            }
        }

        private sealed class Lease : IDisposable
        {
            private AsyncInteractionGate _owner;

            public Lease(AsyncInteractionGate owner)
            {
                _owner = owner;
            }

            public void Dispose()
            {
                AsyncInteractionGate owner = Interlocked.Exchange(ref _owner, null);
                owner?.Release();
            }
        }
    }
}
