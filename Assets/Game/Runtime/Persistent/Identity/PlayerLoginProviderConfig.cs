using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Systems.Authentication;
using UnityArchitect.Systems.Threading;

namespace Game.Persistent
{
    /// <summary>Reusable login settings. A cloud decides whether it can exchange this provider's credentials.</summary>
    public abstract class PlayerLoginProviderConfig : ScriptableObject
    {
        [SerializeField, HideInInspector]
        private string[] enabledHosts = Array.Empty<string>();

        public abstract string ProviderId { get; }
        public abstract string DisplayName { get; }
        public abstract bool SupportsHost(string hostId);
        public abstract string GetUnavailableReason();
        public abstract IPlayerLoginProvider CreateProvider(IMainThreadDispatcher dispatcher);

        public void Validate()
        {
            GameLoginProviderCatalog.ValidateId(ProviderId, "Login provider ID");
            if (string.IsNullOrWhiteSpace(DisplayName) || DisplayName.Length > 128 ||
                DisplayName != DisplayName.Trim() || enabledHosts == null)
            {
                throw new InvalidOperationException("Login requires a display name and execution host list.");
            }
            HashSet<string> unique = new HashSet<string>(StringComparer.Ordinal);
            foreach (string host in enabledHosts)
            {
                GameLoginProviderCatalog.ValidateId(host, "Enabled login host");
                if (!unique.Add(host) || !SupportsHost(host))
                {
                    throw new InvalidOperationException($"Login '{ProviderId}' repeats or does not support '{host}'.");
                }
            }
        }

        internal void Validate(PlayerLoginPlatformCatalog catalog)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }
            Validate();
            foreach (string host in enabledHosts)
            {
                catalog.GetRequired(host);
            }
        }

        public bool IsEnabledFor(string hostId)
        {
            Validate();
            return Array.IndexOf(enabledHosts, hostId) >= 0;
        }
    }
}
