using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.IAP
{
    /// <summary>
    /// Device ids Unity knows without an attribution SDK: the device id, and on iOS the vendor id. Used when no
    /// provider (such as Adjust) registers an <see cref="IIAPDeviceIdSource"/>. Read on the calling thread.
    /// </summary>
    public sealed class UnityIAPDeviceIdSource : IIAPDeviceIdSource
    {
        public static readonly UnityIAPDeviceIdSource Instance = new UnityIAPDeviceIdSource();

        public Task<IAPDeviceIds> GetAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new IAPDeviceIds(SystemInfo.deviceUniqueIdentifier, VendorId()));
        }

        private static string VendorId()
        {
#if UNITY_IOS && !UNITY_EDITOR
            return UnityEngine.iOS.Device.vendorIdentifier;
#else
            return string.Empty;
#endif
        }
    }
}
