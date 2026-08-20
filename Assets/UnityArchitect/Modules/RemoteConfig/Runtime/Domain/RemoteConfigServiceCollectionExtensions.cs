using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Systems.RemoteConfig
{
    public static class RemoteConfigServiceCollectionExtensions
    {
        public static ServiceCollection AddRemoteConfig(
            this ServiceCollection services,
            IReadOnlyDictionary<string, RemoteConfigValue> defaults,
            string cacheKey,
            IRemoteConfigSource source = null,
            IRemoteConfigSnapshotApplier snapshotApplier = null)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            SaveKeyValidator.Validate(cacheKey);
            IReadOnlyDictionary<string, RemoteConfigValue>
                normalizedDefaults = RemoteConfigValues.Normalize(
                    defaults ??
                    new Dictionary<string, RemoteConfigValue>(
                        StringComparer.Ordinal),
                    nameof(defaults));

            services.AddSingleton<RemoteConfigService>(
                provider => new RemoteConfigService(
                    provider.GetRequiredService<ISaveService>(),
                    normalizedDefaults,
                    cacheKey,
                    source,
                    snapshotApplier ??
                    provider.GetService(
                        typeof(IRemoteConfigSnapshotApplier)) as
                        IRemoteConfigSnapshotApplier));
            services.AddSingleton<IRemoteConfigService>(
                provider => provider.GetRequiredService<
                    RemoteConfigService>());

            return services;
        }
    }
}
