using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Privacy
{
    /// <summary>
    /// Source of consent decisions (a consent platform SDK or app-owned storage). The service owns the provider
    /// and serializes calls to it.
    /// </summary>
    public interface IPrivacyConsentProvider : IDisposable
    {
        /// <summary>Gets the latest snapshot reported by the provider.</summary>
        PrivacyConsentProviderSnapshot Current { get; }

        /// <summary>Raised after <see cref="Current"/> changes.</summary>
        event Action<PrivacyConsentProviderSnapshot> Changed;

        /// <summary>Starts the provider for the catalog purposes.</summary>
        Task InitializeAsync(
            IReadOnlyList<PrivacyConsentDefinition> purposes,
            CancellationToken cancellationToken = default);

        /// <summary>Reloads the consent state from the underlying source.</summary>
        Task RefreshAsync(CancellationToken cancellationToken = default);

        /// <summary>Shows the consent flow when one is required.</summary>
        Task RequestConsentAsync(CancellationToken cancellationToken = default);

        /// <summary>Shows the privacy options form.</summary>
        Task ShowPrivacyOptionsAsync(CancellationToken cancellationToken = default);
    }
}
