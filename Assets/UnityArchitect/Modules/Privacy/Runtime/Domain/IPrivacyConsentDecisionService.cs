using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Privacy
{
    public interface IPrivacyConsentDecisionService
    {
        Task SetConsentAsync(
            string purposeId,
            PrivacyConsentStatus status,
            CancellationToken cancellationToken = default);
    }

    public interface IPrivacyConsentDecisionProvider
    {
        Task SetConsentAsync(
            string purposeId,
            PrivacyConsentStatus status,
            CancellationToken cancellationToken = default);
    }
}
