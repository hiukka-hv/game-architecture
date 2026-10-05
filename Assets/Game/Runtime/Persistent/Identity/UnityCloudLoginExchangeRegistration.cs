using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using UnityArchitect.Systems.Authentication;

namespace Game.Persistent
{
    /// <summary>Captured cloud exchange metadata; delegates must not depend on mutable configuration assets.</summary>
    public sealed class UnityCloudLoginExchangeRegistration
    {
        private readonly HashSet<string> _hosts;
        private readonly Func<IAuthenticationService, PlayerLoginCredential, Task> _exchange;

        public UnityCloudLoginExchangeRegistration(string providerId, string credentialKind,
            IEnumerable<string> supportedHosts, Func<IAuthenticationService, PlayerLoginCredential, Task> exchange)
        {
            GameLoginProviderCatalog.ValidateId(providerId, "Exchange provider ID");
            GameLoginProviderCatalog.ValidateId(credentialKind, "Exchange credential kind");
            if (supportedHosts == null)
            {
                throw new ArgumentNullException(nameof(supportedHosts));
            }
            _exchange = exchange ?? throw new ArgumentNullException(nameof(exchange));
            _hosts = new HashSet<string>(StringComparer.Ordinal);
            List<string> hosts = new List<string>();
            foreach (string host in supportedHosts)
            {
                GameLoginProviderCatalog.ValidateId(host, "Exchange platform ID");
                if (!_hosts.Add(host))
                {
                    throw new ArgumentException("Exchange platforms must be unique.", nameof(supportedHosts));
                }
                hosts.Add(host);
            }
            if (hosts.Count == 0)
            {
                throw new ArgumentException("An exchange must support at least one platform.", nameof(supportedHosts));
            }
            ProviderId = providerId;
            CredentialKind = credentialKind;
            SupportedHosts = hosts.AsReadOnly();
        }

        public string ProviderId { get; }
        public string CredentialKind { get; }
        public IReadOnlyList<string> SupportedHosts { get; }

        public bool SupportsHost(string hostId) => hostId != null && _hosts.Contains(hostId);

        /// <summary>Called on the SDK thread by the login adapter, which owns cancellation and drain.</summary>
        public Task ExchangeAsync(IAuthenticationService authentication, PlayerLoginCredential credential)
        {
            if (authentication == null)
            {
                throw new ArgumentNullException(nameof(authentication));
            }
            if (credential == null)
            {
                throw new ArgumentNullException(nameof(credential));
            }
            if (credential.ProviderId != ProviderId || credential.Kind != CredentialKind)
            {
                throw new InvalidOperationException("The credential does not match the configured cloud exchange.");
            }
            // Fail before invoking the SDK if the credential has already been released.
            _ = credential.Secret;
            return _exchange(authentication, credential) ??
                throw new InvalidOperationException("The cloud exchange returned no operation.");
        }
    }
}
