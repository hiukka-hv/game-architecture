using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Logging;

namespace UnityArchitect.Platforms.Unity.Pooling
{
    internal sealed partial class UnityGameObjectPoolService
    {
        private void OnLowMemory()
        {
            if (Volatile.Read(ref _shutdownState) != 0)
            {
                return;
            }

            _ = ReleaseIdleOnLowMemoryAsync();
        }

        private async Task ReleaseIdleOnLowMemoryAsync()
        {
            // Event boundary: every failure is caught here, so the discarded task
            // never faults unobserved.
            try
            {
                await ClearAllInactiveAsync();
            }
            catch (Exception exception)
            {
                if (Volatile.Read(ref _shutdownState) != 0)
                {
                    return; // Shutdown won the race and releases everything.
                }

                ReportLowMemoryFailure(exception);
            }
        }

        /// <summary>Releases the idle instances of every key; rented instances stay with their callers.</summary>
        internal async Task ClearAllInactiveAsync(CancellationToken cancellationToken = default)
        {
            string[] keys;

            await _stateGate.WaitAsync(cancellationToken);

            try
            {
                ThrowIfUnavailable();
                keys = new string[_pools.Count];
                _pools.Keys.CopyTo(keys, 0);
            }
            finally
            {
                _stateGate.Release();
            }

            for (int index = 0; index < keys.Length; index++)
            {
                await ClearInactiveAsync(keys[index], cancellationToken);
            }
        }

        private void DetachLowMemory()
        {
            IUnityLifecycle lifecycle =
                Interlocked.Exchange(ref _lifecycle, null);

            if (lifecycle != null)
            {
                lifecycle.LowMemory -= OnLowMemory;
            }
        }

        private void ReportLowMemoryFailure(Exception exception)
        {
            const string message = "GameObject pool failed to release idle instances on a low-memory warning.";
            if (_log != null)
            {
                _log.Error(message, exception);
                return;
            }

            UnityEngine.Debug.LogException(new InvalidOperationException(message, exception));
        }
    }
}
