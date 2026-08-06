using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Privacy
{
    public interface IPrivacyConsentService
    {
        PrivacyConsentServiceSnapshot Current { get; }

        event Action<PrivacyConsentServiceSnapshot> Changed;

        Task InitializeAsync(
            CancellationToken cancellationToken = default);

        Task RefreshAsync(
            CancellationToken cancellationToken = default);

        Task RequestConsentAsync(
            CancellationToken cancellationToken = default);

        Task ShowPrivacyOptionsAsync(
            CancellationToken cancellationToken = default);

        bool CanCollect(string purposeId);
    }
}
