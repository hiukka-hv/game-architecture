using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Persistent
{
    [Serializable]
    public sealed class PlayerCloudLoginConfig
    {
        [SerializeField]
        private PlayerLoginProviderConfig provider;
        [SerializeField]
        private string[] platforms = Array.Empty<string>();

        public PlayerLoginProviderConfig Provider => provider;
        public bool IsEnabledFor(string platform) => Array.IndexOf(platforms, platform) >= 0;

        public void Validate() => ValidateCore(null);

        internal void Validate(PlayerLoginPlatformCatalog catalog) =>
            ValidateCore(catalog ?? throw new ArgumentNullException(nameof(catalog)));

        private void ValidateCore(PlayerLoginPlatformCatalog catalog)
        {
            if (provider == null || platforms == null)
            {
                throw new InvalidOperationException("Choose a login provider and its enabled platforms.");
            }
            provider.Validate();
            HashSet<string> unique = new HashSet<string>(StringComparer.Ordinal);
            foreach (string platform in platforms)
            {
                if (!unique.Add(platform) || !provider.SupportsHost(platform))
                {
                    throw new InvalidOperationException(
                        $"Login '{provider.ProviderId}' repeats or does not support platform '{platform}'.");
                }
                catalog?.GetRequired(platform);
            }
        }
    }
}
