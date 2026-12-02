using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Advertising
{
    /// <summary>
    /// Collects and tracks the user consent required before ads can load.
    /// </summary>
    public interface IAdvertisingConsentService : IDisposable
    {
        /// <summary>Gets the latest consent snapshot.</summary>
        AdvertisingConsentSnapshot Current { get; }

        /// <summary>Raised after <see cref="Current"/> changes.</summary>
        event Action<AdvertisingConsentSnapshot> Changed;

        /// <summary>Reads consent and shows the consent form when required.</summary>
        Task InitializeAsync(CancellationToken cancellationToken = default);

        /// <summary>Re-reads consent state from the provider.</summary>
        Task RefreshAsync(CancellationToken cancellationToken = default);

        /// <summary>Shows the form where the user changes consent.</summary>
        Task ShowPrivacyOptionsAsync(CancellationToken cancellationToken = default);
    }
}
