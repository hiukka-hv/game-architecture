using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Privacy
{
    /// <summary>
    /// Single gate for deciding whether data may be collected for a purpose. Collection is denied until the
    /// service is ready and the provider reports consent for that purpose.
    /// </summary>
    public interface IPrivacyConsentService
    {
        /// <summary>Gets the latest immutable snapshot of the service state and consent records.</summary>
        PrivacyConsentServiceSnapshot Current { get; }

        /// <summary>Raised after <see cref="Current"/> changes.</summary>
        event Action<PrivacyConsentServiceSnapshot> Changed;

        /// <summary>Starts the provider once; repeated calls share the same initialization.</summary>
        Task InitializeAsync(CancellationToken cancellationToken = default);

        /// <summary>Asks the provider for the latest consent state.</summary>
        Task RefreshAsync(CancellationToken cancellationToken = default);

        /// <summary>Shows the consent flow when the provider requires one.</summary>
        Task RequestConsentAsync(CancellationToken cancellationToken = default);

        /// <summary>Shows the privacy options form so the user can change an earlier decision.</summary>
        Task ShowPrivacyOptionsAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Returns whether data may be collected for the purpose. Throws <see cref="ArgumentException"/> when the id is
        /// invalid or not in the catalog.
        /// </summary>
        bool CanCollect(string purposeId);
    }
}
