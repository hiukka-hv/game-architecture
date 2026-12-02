using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Privacy
{
    /// <summary>
    /// Records an app-owned consent decision through the service. Only works when the provider is an
    /// <see cref="IPrivacyConsentDecisionProvider"/>.
    /// </summary>
    public interface IPrivacyConsentDecisionService
    {
        /// <summary>Stores <see cref="PrivacyConsentStatus.Granted"/> or <see cref="PrivacyConsentStatus.Denied"/> for the purpose.</summary>
        Task SetConsentAsync(
            string purposeId,
            PrivacyConsentStatus status,
            CancellationToken cancellationToken = default);
    }
}
