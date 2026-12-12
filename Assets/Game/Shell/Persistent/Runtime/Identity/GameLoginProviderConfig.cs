using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Persistent
{
    /// <summary>Legacy ID-list compatibility for existing callers. New composition uses cloud-owned login assets.</summary>
    public sealed class GameLoginProviderConfig : ScriptableObject
    {
        [SerializeField]
        [Tooltip("Execution hosts, such as editor, android, ios, windows, macos, linux or webgl.")]
        private HostOptions[] hosts = Array.Empty<HostOptions>();

        /// <summary>
        /// Validates authored IDs and duplicates across the asset. Adapter support/readiness is checked separately
        /// when resolving a specific execution host, so other-platform SDKs are not required in this build.
        /// </summary>
        public void Validate()
        {
            if (hosts == null)
            {
                throw new InvalidOperationException("Login provider host configuration cannot be null.");
            }
            HashSet<string> hostIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (HostOptions host in hosts)
            {
                if (host == null)
                {
                    throw new InvalidOperationException("Login provider configuration contains a null host entry.");
                }
                GameLoginProviderCatalog.ValidateId(host.Id, "Configured execution host");
                if (!hostIds.Add(host.Id))
                {
                    throw new InvalidOperationException($"Login execution host '{host.Id}' is configured twice.");
                }
                if (host.Providers == null)
                {
                    throw new InvalidOperationException($"Login provider list for '{host.Id}' cannot be null.");
                }
                HashSet<string> providerIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (ProviderOptions provider in host.Providers)
                {
                    if (provider == null)
                    {
                        throw new InvalidOperationException($"Login provider list for '{host.Id}' contains null.");
                    }
                    GameLoginProviderCatalog.ValidateId(provider.Id, $"Provider configured for '{host.Id}'");
                    if (!providerIds.Add(provider.Id))
                    {
                        throw new InvalidOperationException(
                            $"Login provider '{provider.Id}' is configured twice for '{host.Id}'.");
                    }
                }
            }
        }

        internal IReadOnlyList<string> CaptureEnabledIds(string hostId)
        {
            GameLoginProviderCatalog.ValidateId(hostId, "Execution host");
            Validate();
            List<string> ids = new List<string>();
            foreach (HostOptions host in hosts)
            {
                if (host.Id != hostId)
                {
                    continue;
                }
                foreach (ProviderOptions provider in host.Providers)
                {
                    if (provider.IsEnabled)
                    {
                        ids.Add(provider.Id);
                    }
                }
            }
            return ids.AsReadOnly();
        }

        [Serializable]
        private sealed class HostOptions
        {
            [SerializeField]
            private string id = "";
            [SerializeField]
            [Tooltip("List order is the login choice display order for this host.")]
            private ProviderOptions[] providers = Array.Empty<ProviderOptions>();

            internal string Id => id;
            internal ProviderOptions[] Providers => providers;
        }

        [Serializable]
        private sealed class ProviderOptions
        {
            [SerializeField]
            private string id = "";
            [SerializeField]
            private bool isEnabled = false;

            internal string Id => id;
            internal bool IsEnabled => isEnabled;
        }
    }
}
