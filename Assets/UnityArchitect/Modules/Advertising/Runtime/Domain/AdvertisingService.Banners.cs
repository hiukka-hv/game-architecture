using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Advertising
{
    internal sealed partial class AdvertisingService
    {
        public async Task<AdvertisingOperationResult> ShowDisplayAsync(
            string placementId,
            CancellationToken cancellationToken = default)
        {
            AdvertisingPlacementDefinition placement =
                RequirePlacement(placementId);
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();

            if (!placement.IsDisplay)
            {
                return new AdvertisingOperationResult(
                    placement.Id,
                    AdvertisingOperationStatus.Failed,
                    "Only display placements can use ShowDisplayAsync.");
            }

            AdvertisingOperationResult preload =
                await PreloadAsync(
                        placement.Id,
                        cancellationToken)
                    .ConfigureAwait(false);

            if (preload.Status == AdvertisingOperationStatus.Failed ||
                preload.Status == AdvertisingOperationStatus.NotReady)
            {
                return preload;
            }

            AdvertisingServiceSnapshot snapshot = Current;

            if (!snapshot.TryGetPlacement(
                    placement.Id,
                    out AdvertisingPlacementSnapshot current))
            {
                return new AdvertisingOperationResult(
                    placement.Id,
                    AdvertisingOperationStatus.Failed,
                    "Advertising provider omitted the display placement.");
            }

            if (current.IsRemoved)
            {
                return OperationSkipped(
                    placement.Id,
                    "Advertising placement is removed.");
            }

            if (current.Availability == AdvertisingAvailability.Ready)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return await SetDisplayVisibleAsync(
                        placement.Id,
                        true,
                        cancellationToken)
                    .ConfigureAwait(false);
            }

            if (current.Availability == AdvertisingAvailability.Loading)
            {
                return OperationNotReady(
                    placement.Id,
                    "Display placement is loading.");
            }

            return preload.Status == AdvertisingOperationStatus.Skipped
                ? preload
                : OperationNotReady(
                    placement.Id,
                    "Display placement is not ready.");
        }
    }
}
