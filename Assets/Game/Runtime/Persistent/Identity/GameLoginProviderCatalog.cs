using System;
using System.Collections.Generic;

namespace Game.Persistent
{
    /// <summary>Immutable metadata supplied by Game composition for the provider adapters it includes.</summary>
    internal sealed class GameLoginProviderCatalog
    {
        private readonly Dictionary<string, Provider> _providers =
            new Dictionary<string, Provider>(StringComparer.Ordinal);

        internal GameLoginProviderCatalog(IEnumerable<Provider> providers)
        {
            if (providers == null)
            {
                throw new ArgumentNullException(nameof(providers));
            }
            foreach (Provider provider in providers)
            {
                if (provider == null)
                {
                    throw new ArgumentException("Login provider registrations cannot contain null.", nameof(providers));
                }
                if (_providers.ContainsKey(provider.Id))
                {
                    throw new ArgumentException($"Login provider '{provider.Id}' is registered twice.",
                        nameof(providers));
                }
                _providers.Add(provider.Id, provider);
            }
        }

        internal Provider GetRequired(string providerId, string hostId)
        {
            if (!_providers.TryGetValue(providerId, out Provider provider))
            {
                throw new InvalidOperationException(
                    $"Login provider '{providerId}' is enabled for '{hostId}' but has no registered adapter metadata.");
            }
            if (!provider.Supports(hostId))
            {
                throw new InvalidOperationException(
                    $"Login provider '{providerId}' does not support execution host '{hostId}'.");
            }
            return provider;
        }

        internal static void ValidateId(string id, string field)
        {
            if (string.IsNullOrEmpty(id) || id.Length > 64)
            {
                throw new ArgumentException(
                    $"{field} must be a nonempty lowercase dotted ID of at most 64 characters.");
            }
            bool isSegmentStart = true;
            foreach (char character in id)
            {
                if (character == '.')
                {
                    if (isSegmentStart)
                    {
                        throw new ArgumentException($"{field} contains an empty ID segment.");
                    }
                    isSegmentStart = true;
                    continue;
                }
                bool isLetter = character >= 'a' && character <= 'z';
                bool isDigit = character >= '0' && character <= '9';
                if (!isLetter && !(isDigit && !isSegmentStart))
                {
                    throw new ArgumentException($"{field} must use lowercase ID segments beginning with a letter.");
                }
                isSegmentStart = false;
            }
            if (isSegmentStart)
            {
                throw new ArgumentException($"{field} contains an empty final ID segment.");
            }
        }

        internal sealed class Provider
        {
            private readonly HashSet<string> _hosts = new HashSet<string>(StringComparer.Ordinal);

            internal Provider(string id, string displayName, IEnumerable<string> supportedHosts)
            {
                ValidateId(id, "Provider ID");
                if (string.IsNullOrWhiteSpace(displayName) || displayName.Length > 128 ||
                    displayName != displayName.Trim())
                {
                    throw new ArgumentException("Provider display name must be unpadded and 1-128 characters.",
                        nameof(displayName));
                }
                if (supportedHosts == null)
                {
                    throw new ArgumentNullException(nameof(supportedHosts));
                }
                foreach (string host in supportedHosts)
                {
                    ValidateId(host, $"Execution host for '{id}'");
                    if (!_hosts.Add(host))
                    {
                        throw new ArgumentException($"Provider '{id}' repeats execution host '{host}'.",
                            nameof(supportedHosts));
                    }
                }
                if (_hosts.Count == 0)
                {
                    throw new ArgumentException($"Provider '{id}' needs at least one supported execution host.",
                        nameof(supportedHosts));
                }
                Id = id;
                DisplayName = displayName;
            }

            internal string Id { get; }
            internal string DisplayName { get; }
            internal bool Supports(string hostId) => _hosts.Contains(hostId);
        }
    }
}
