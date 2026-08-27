using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Threading;
using UnityArchitect.Systems.RemoteConfig;
using UnityArchitect.Systems.Save;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.RemoteConfig
{
    public sealed class UnityRemoteConfigModule : IModule
    {
        private static readonly IReadOnlyList<Type> CacheDependencies =
            new[]
            {
                typeof(SaveModule),
                typeof(UnityMainThreadModule)
            };
        private static readonly IReadOnlyList<Type> NoCacheDependencies =
            new[] { typeof(UnityMainThreadModule) };

        private readonly RemoteConfigConfig _config;

        public IReadOnlyList<Type> Dependencies => _config.IsCacheEnabled
            ? CacheDependencies
            : NoCacheDependencies;

        public UnityRemoteConfigModule(RemoteConfigConfig config)
        {
            _config = config ??
                throw new ArgumentNullException(nameof(config));
        }

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            _config.Validate();
            IReadOnlyDictionary<string, RemoteConfigValue> defaults =
                _config.CreateDefaults();
            IRemoteConfigSource source = _config.CreateSource(defaults);

            if (_config.Source != null && source == null)
            {
                throw new InvalidOperationException(
                    $"Remote Config source '{_config.Source.name}' " +
                    "returned no runtime provider.");
            }

            _config.ApplyDefaultsToOutputs();
            services.AddSingleton(_config);
            if (_config.HasOutputVariables)
            {
                services.AddSingleton<IRemoteConfigSnapshotApplier>(
                    provider => _config.CreateSnapshotApplier(
                        provider.GetRequiredService<
                            IMainThreadDispatcher>()));
            }
            services.AddRemoteConfig(
                defaults,
                _config.CacheKey,
                source,
                null,
                _config.IsCacheEnabled);
        }
    }
}
