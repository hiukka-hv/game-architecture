using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Advertising
{
    public interface IAdvertisingPresentationLease
    {
        Task ReleaseAsync(
            CancellationToken cancellationToken = default);
    }

    public interface IAdvertisingPresentationGuard
    {
        Task<IAdvertisingPresentationLease> AcquireAsync(
            string placementId,
            AdvertisingBehavior behavior,
            CancellationToken cancellationToken = default);
    }

    internal sealed class NoOpAdvertisingPresentationGuard :
        IAdvertisingPresentationGuard,
        IAdvertisingPresentationLease
    {
        public static readonly NoOpAdvertisingPresentationGuard Instance =
            new NoOpAdvertisingPresentationGuard();

        private NoOpAdvertisingPresentationGuard()
        {
        }

        public Task<IAdvertisingPresentationLease> AcquireAsync(
            string placementId,
            AdvertisingBehavior behavior,
            CancellationToken cancellationToken = default)
        {
            AdvertisingPlacementId.Require(
                placementId,
                nameof(placementId));

            if (!Enum.IsDefined(typeof(AdvertisingBehavior), behavior))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(behavior),
                    behavior,
                    "Unsupported advertising behavior.");
            }

            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult<IAdvertisingPresentationLease>(this);
        }

        public Task ReleaseAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }
}
