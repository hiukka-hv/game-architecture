using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Systems.RemoteConfig
{
    public sealed class RemoteConfigModule : IModule
    {
        private const string DefaultCacheKey = "remote-config";

        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[] { typeof(SaveModule) };

        private readonly IReadOnlyDictionary<
            string,
            RemoteConfigValue> _defaults;
        private readonly string _cacheKey;
        private readonly IRemoteConfigSource _source;
        private readonly IRemoteConfigSnapshotApplier _snapshotApplier;

        public IReadOnlyList<Type> Dependencies =>
            ModuleDependencies;

        public RemoteConfigModule()
            : this(null, DefaultCacheKey, null, null)
        {
        }

        public RemoteConfigModule(
            IReadOnlyDictionary<string, RemoteConfigValue> defaults,
            string cacheKey,
            IRemoteConfigSource source = null,
            IRemoteConfigSnapshotApplier snapshotApplier = null)
        {
            _defaults = defaults;
            _cacheKey = cacheKey;
            _source = source;
            _snapshotApplier = snapshotApplier;
        }

        public void ConfigureServices(
            ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddRemoteConfig(
                _defaults,
                _cacheKey,
                _source,
                _snapshotApplier);
        }
    }
}
