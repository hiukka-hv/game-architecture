using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Advertising
{
    /// <summary>
    /// Optional provider capability for positioning a platform-native ad view.
    /// Visibility and destruction remain owned by IAdvertisingGateway.
    /// </summary>
    public interface IAdvertisingNativeOverlayGateway
    {
        Task<AdvertisingOperationResult> UpdateNativeOverlayAsync(
            AdvertisingNativeOverlayRequest request,
            CancellationToken cancellationToken = default);
    }
}
