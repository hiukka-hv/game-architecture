using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Systems.Threading;

namespace Game.Persistent
{
    /// <summary>One cloud owns its login choices, credential exchanges and progress backend factory.</summary>
    public abstract class PlayerProgressCloudConfig : ScriptableObject
    {
        [SerializeField, HideInInspector]
        private PlayerLoginProviderConfig[] loginProviders = Array.Empty<PlayerLoginProviderConfig>();

        [SerializeField]
        private PlayerCloudLoginConfig[] logins = Array.Empty<PlayerCloudLoginConfig>();
        [SerializeField]
        private PlayerCloudAutoSaveConfig autoSave = new PlayerCloudAutoSaveConfig();

        public PlayerCloudAutoSaveConfig AutoSave => autoSave;

        /// <summary>Configure one immutable catalog shared by runtime resolution, validation and authoring.</summary>
        public virtual PlayerLoginPlatformCatalog PlatformCatalog => PlayerLoginPlatformCatalog.Default;

        public abstract string CloudId { get; }
        public abstract bool SupportsLogin(string providerId);
        public abstract PlayerCloudRuntime CreateRuntime(string hostId, IMainThreadDispatcher dispatcher);

        /// <summary>Optional cross-player read adapter; absence preserves ordinary account and progress behavior.</summary>
        public virtual IPlayerProgressQaLookupProvider CreateQaLookupProvider(PlayerCloudRuntime runtime,
            IMainThreadDispatcher dispatcher) => null;

        public virtual void Validate()
        {
            GameLoginProviderCatalog.ValidateId(CloudId, "Cloud ID");
            PlayerLoginPlatformCatalog catalog = PlatformCatalog ??
                throw new InvalidOperationException($"Cloud '{CloudId}' requires a platform catalog.");
            if (autoSave == null || logins == null)
            {
                throw new InvalidOperationException("Cloud login and auto-save settings are required.");
            }
            autoSave.Validate();
            if (logins.Length > 0)
            {
                HashSet<string> configured = new HashSet<string>(StringComparer.Ordinal);
                foreach (PlayerCloudLoginConfig login in logins)
                {
                    if (login == null)
                    {
                        throw new InvalidOperationException("Cloud login entry is missing.");
                    }
                    login.Validate(catalog);
                    if (!configured.Add(login.Provider.ProviderId) || !SupportsLogin(login.Provider.ProviderId))
                    {
                        throw new InvalidOperationException("Cloud login is duplicated or has no credential exchange.");
                    }
                }
                return;
            }
            if (loginProviders == null)
            {
                throw new InvalidOperationException("Cloud login list cannot be null.");
            }
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (PlayerLoginProviderConfig login in loginProviders)
            {
                if (login == null)
                {
                    throw new InvalidOperationException($"Cloud '{CloudId}' has an empty login reference.");
                }
                login.Validate(catalog);
                if (!ids.Add(login.ProviderId))
                {
                    throw new InvalidOperationException($"Cloud '{CloudId}' repeats login '{login.ProviderId}'.");
                }
                if (!SupportsLogin(login.ProviderId))
                {
                    throw new InvalidOperationException(
                        $"Cloud '{CloudId}' has no credential exchange for login '{login.ProviderId}'.");
                }
            }
        }

        public IReadOnlyList<PlayerLoginProviderConfig> CaptureLogins(string hostId)
        {
            GameLoginProviderCatalog.ValidateId(hostId, "Execution host");
            Validate();
            PlatformCatalog.GetRequired(hostId);
            List<PlayerLoginProviderConfig> result = new List<PlayerLoginProviderConfig>();
            if (logins.Length > 0)
            {
                foreach (PlayerCloudLoginConfig login in logins)
                {
                    if (login.IsEnabledFor(hostId))
                    {
                        result.Add(login.Provider);
                    }
                }
                return result.AsReadOnly();
            }
            // Read legacy assets without silently losing their configured login choices.
            foreach (PlayerLoginProviderConfig login in loginProviders)
            {
                if (login.IsEnabledFor(hostId))
                {
                    result.Add(login);
                }
            }
            return result.AsReadOnly();
        }
    }
}
