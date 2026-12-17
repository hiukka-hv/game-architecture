using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.IAP
{
    /// <summary>
    /// Device and attribution ids a purchase backend can match a purchase to. An id that is not known is empty.
    /// </summary>
    public sealed class IAPDeviceIds
    {
        public IAPDeviceIds(string deviceId, string vendorId, string attributionId = "", string advertisingId = "")
        {
            DeviceId = deviceId ?? string.Empty;
            VendorId = vendorId ?? string.Empty;
            AttributionId = attributionId ?? string.Empty;
            AdvertisingId = advertisingId ?? string.Empty;
        }

        /// <summary>The engine's device id (<c>SystemInfo.deviceUniqueIdentifier</c> in Unity).</summary>
        public string DeviceId { get; }

        /// <summary>The iOS vendor id (IDFV); empty on other platforms.</summary>
        public string VendorId { get; }

        /// <summary>The attribution service's device id, such as the Adjust id.</summary>
        public string AttributionId { get; }

        /// <summary>The advertising id: IDFA on iOS (needs tracking consent), Google Advertising ID on Android.</summary>
        public string AdvertisingId { get; }
    }

    /// <summary>
    /// Gives the ids a purchase report carries. Must not throw for a missing id: it returns it empty, and it returns
    /// in bounded time so a report is never held up by an attribution SDK that does not answer.
    /// </summary>
    public interface IIAPDeviceIdSource
    {
        Task<IAPDeviceIds> GetAsync(CancellationToken cancellationToken);
    }
}
