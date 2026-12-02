using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Privacy
{
    /// <summary>
    /// Implemented by providers that let the app record decisions itself instead of delegating to a consent platform.
    /// </summary>
    public interface IPrivacyConsentDecisionProvider
    {
        /// <summary>Stores the decision for the purpose.</summary>
        Task SetConsentAsync(
            string purposeId,
            PrivacyConsentStatus status,
            CancellationToken cancellationToken = default);
    }
}
