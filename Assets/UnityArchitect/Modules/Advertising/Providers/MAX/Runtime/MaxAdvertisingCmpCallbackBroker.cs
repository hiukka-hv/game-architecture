using System;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    internal sealed class MaxAdvertisingCmpRequest
    {
        private readonly object _sync = new object();
        private Action<MaxCmpError> _completion;

        public MaxAdvertisingCmpRequest(Action<MaxCmpError> completion)
        {
            _completion = completion
                ?? throw new ArgumentNullException(nameof(completion));
        }

        public void Complete(MaxCmpError error)
        {
            Action<MaxCmpError> completion;

            lock (_sync)
            {
                completion = _completion;
                _completion = null;
            }

            completion?.Invoke(error);
        }

        public void Abandon()
        {
            lock (_sync)
            {
                _completion = null;
            }
        }
    }

    internal static class MaxAdvertisingCmpCallbackBroker
    {
        private static readonly object Sync = new object();
        private static MaxAdvertisingCmpRequest _activeRequest;

        public static bool TryBegin(MaxAdvertisingCmpRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            lock (Sync)
            {
                if (_activeRequest != null)
                {
                    return false;
                }

                _activeRequest = request;
            }

            try
            {
                MaxSdk.CmpService.ShowCmpForExistingUser(HandleCompleted);
                return true;
            }
            catch
            {
                lock (Sync)
                {
                    if (ReferenceEquals(_activeRequest, request))
                    {
                        _activeRequest = null;
                    }
                }

                throw;
            }
        }

        private static void HandleCompleted(MaxCmpError error)
        {
            MaxAdvertisingCmpRequest request;

            lock (Sync)
            {
                request = _activeRequest;
                _activeRequest = null;
            }

            request?.Complete(error);
        }
    }
}
