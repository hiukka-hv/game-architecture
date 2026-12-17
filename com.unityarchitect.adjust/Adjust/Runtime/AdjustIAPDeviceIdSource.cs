using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.Adjust
{
    /// <summary>
    /// Adds the Adjust id and the advertising id to the ids Unity knows. Each Adjust answer waits at most
    /// <see cref="Timeout"/>; an id Adjust has not given in time, or before it starts, stays empty.
    /// </summary>
    internal sealed class AdjustIAPDeviceIdSource : IIAPDeviceIdSource
    {
        internal static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

        private readonly AdjustRuntime _runtime;
        private readonly IIAPDeviceIdSource _device;
        private readonly TimeSpan _timeout;

        public AdjustIAPDeviceIdSource(AdjustRuntime runtime, IIAPDeviceIdSource device, TimeSpan timeout)
        {
            _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
            _device = device ?? throw new ArgumentNullException(nameof(device));
            _timeout = timeout;
        }

        public async Task<IAPDeviceIds> GetAsync(CancellationToken cancellationToken)
        {
            IAPDeviceIds device = await _device.GetAsync(cancellationToken);
            if (!_runtime.IsStarted)
            {
                return device;
            }

            string adid = await AskAsync(_runtime.GetAdidAsync, cancellationToken);
            string advertisingId = await AskAsync(_runtime.GetAdvertisingIdAsync, cancellationToken);
            return new IAPDeviceIds(device.DeviceId, device.VendorId, adid, advertisingId);
        }

        private async Task<string> AskAsync(Func<CancellationToken, Task<string>> ask,
            CancellationToken cancellationToken)
        {
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                timeout.CancelAfter(_timeout);
                try
                {
                    return await ask(timeout.Token) ?? string.Empty;
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    return string.Empty;
                }
                catch (InvalidOperationException)
                {
                    // Adjust stopped between the check and the call; the id stays unknown.
                    return string.Empty;
                }
            }
        }
    }
}
