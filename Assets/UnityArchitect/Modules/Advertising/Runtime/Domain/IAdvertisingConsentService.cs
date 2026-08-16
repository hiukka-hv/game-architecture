using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Advertising
{
    public interface IAdvertisingConsentService : IDisposable
    {
        AdvertisingConsentSnapshot Current { get; }

        event Action<AdvertisingConsentSnapshot> Changed;

        Task InitializeAsync(
            CancellationToken cancellationToken = default);

        Task RefreshAsync(
            CancellationToken cancellationToken = default);

        Task ShowPrivacyOptionsAsync(
            CancellationToken cancellationToken = default);
    }
}
