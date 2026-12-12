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

        [SerializeField, Tooltip("Optional player lookup asset. The selected provider owns access and routing.")]
        private PlayerProgressLookupConfig lookupProvider;

        public PlayerCloudAutoSaveConfig AutoSave => autoSave;
        public PlayerProgressLookupConfig LookupProvider => lookupProvider;

        /// <summary>Configure one immutable catalog shared by runtime resolution, validation and authoring.</summary>
        public virtual PlayerLoginPlatformCatalog PlatformCatalog => PlayerLoginPlatformCatalog.Default;

        public abstract string CloudId { get; }
        public abstract bool SupportsLogin(string providerId);
        public virtual bool SupportsLoginOnPlatform(PlayerLoginProviderConfig provider, string platformId)
        {
            return provider != null && SupportsLogin(provider.ProviderId) && provider.SupportsHost(platformId);
        }

        public abstract PlayerCloudRuntime CreateRuntime(string hostId, IMainThreadDispatcher dispatcher);

        /// <summary>Optional cross-player read adapter; absence preserves ordinary account and progress behavior.</summary>
        public virtual IPlayerProgressQaLookupProvider CreateQaLookupProvider(PlayerCloudRuntime runtime,
            IMainThreadDispatcher dispatcher)
        {
            if (lookupProvider == null)
            {
                return null;
            }
            lookupProvider.Validate(this);
            return lookupProvider.CreateProvider(this, runtime, dispatcher) ??
                throw new InvalidOperationException("The selected lookup asset returned no provider.");
        }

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
            lookupProvider?.Validate(this);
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
                    ValidateLoginPlatforms(login.Provider, login.IsEnabledFor, catalog);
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
                ValidateLoginPlatforms(login, login.IsEnabledFor, catalog);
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

        private void ValidateLoginPlatforms(PlayerLoginProviderConfig provider, Func<string, bool> isEnabled,
            PlayerLoginPlatformCatalog catalog)
        {
            foreach (PlayerLoginPlatformDescriptor platform in catalog.Platforms)
            {
                if (isEnabled(platform.Id) && !SupportsLoginOnPlatform(provider, platform.Id))
                {
                    throw new InvalidOperationException(
                        $"Cloud '{CloudId}' cannot use login '{provider.ProviderId}' on '{platform.Id}'.");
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
