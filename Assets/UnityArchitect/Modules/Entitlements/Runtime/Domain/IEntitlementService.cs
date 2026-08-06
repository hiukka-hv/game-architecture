using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Entitlements
{
    public interface IEntitlementService
    {
        EntitlementServiceSnapshot Current { get; }

        event Action<EntitlementServiceSnapshot> Changed;

        Task InitializeAsync(
            CancellationToken cancellationToken = default);

        Task RefreshAsync(
            CancellationToken cancellationToken = default);

        bool HasAccess(string entitlementId);
    }
}
