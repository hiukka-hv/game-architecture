using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Entitlements
{
    public interface IEntitlementProvider : IDisposable
    {
        EntitlementProviderSnapshot Current { get; }

        event Action<EntitlementProviderSnapshot> Changed;

        Task InitializeAsync(
            IReadOnlyList<EntitlementDefinition> definitions,
            CancellationToken cancellationToken = default);

        Task RefreshAsync(
            CancellationToken cancellationToken = default);
    }
}
