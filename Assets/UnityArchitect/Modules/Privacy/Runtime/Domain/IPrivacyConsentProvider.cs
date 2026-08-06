using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Privacy
{
    public interface IPrivacyConsentProvider : IDisposable
    {
        PrivacyConsentProviderSnapshot Current { get; }

        event Action<PrivacyConsentProviderSnapshot> Changed;

        Task InitializeAsync(
            IReadOnlyList<PrivacyConsentDefinition> purposes,
            CancellationToken cancellationToken = default);

        Task RefreshAsync(
            CancellationToken cancellationToken = default);

        Task RequestConsentAsync(
            CancellationToken cancellationToken = default);

        Task ShowPrivacyOptionsAsync(
            CancellationToken cancellationToken = default);
    }
}
