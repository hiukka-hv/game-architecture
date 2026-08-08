using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Privacy
{
    internal sealed partial class PrivacyConsentService
    {
        public async Task SetConsentAsync(
            string purposeId,
            PrivacyConsentStatus status,
            CancellationToken cancellationToken = default)
        {
            string normalized = PrivacyPurposeId.Require(purposeId);
            ValidateUserDecision(status);
            ThrowIfDisposed();

            lock (_sync)
            {
                if (!_purposesById.ContainsKey(normalized))
                {
                    throw new ArgumentException(
                        $"Privacy purpose '{normalized}' is not in the catalog.",
                        nameof(purposeId));
                }
            }

            await InitializeAsync(cancellationToken).ConfigureAwait(false);

            if (!(_provider is IPrivacyConsentDecisionProvider decisions))
            {
                throw new NotSupportedException(
                    "The configured Privacy provider does not accept " +
                    "app-owned consent decisions.");
            }

            await ExecuteProviderAsync(
                    token => decisions.SetConsentAsync(
                        normalized,
                        status,
                        token),
                    cancellationToken,
                    _lifetime.Token)
                .ConfigureAwait(false);

            NotifyChanged(ApplyProviderSnapshot(RequireProviderSnapshot()));
        }

        private static void ValidateUserDecision(
            PrivacyConsentStatus status)
        {
            if (status != PrivacyConsentStatus.Granted &&
                status != PrivacyConsentStatus.Denied)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(status),
                    "An app-owned consent decision must be Granted or Denied.");
            }
        }
    }
}
