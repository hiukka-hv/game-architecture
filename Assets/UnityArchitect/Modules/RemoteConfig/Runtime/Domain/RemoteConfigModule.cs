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

        private static readonly IReadOnlyList<Type> CacheDependencies =
            new[] { typeof(SaveModule) };
        private static readonly IReadOnlyList<Type> NoDependencies =
            Array.Empty<Type>();

        private readonly IReadOnlyDictionary<
            string,
            RemoteConfigValue> _defaults;
        private readonly string _cacheKey;
        private readonly IRemoteConfigSource _source;
        private readonly IRemoteConfigSnapshotApplier _snapshotApplier;
        private readonly bool _isCacheEnabled;

        public IReadOnlyList<Type> Dependencies =>
            _isCacheEnabled ? CacheDependencies : NoDependencies;

        public RemoteConfigModule()
            : this(null, DefaultCacheKey, null, null)
        {
        }

        public RemoteConfigModule(
            IReadOnlyDictionary<string, RemoteConfigValue> defaults,
            string cacheKey,
            IRemoteConfigSource source = null,
            IRemoteConfigSnapshotApplier snapshotApplier = null)
            : this(
                defaults,
                cacheKey,
                source,
                snapshotApplier,
                true)
        {
        }

        public RemoteConfigModule(
            IReadOnlyDictionary<string, RemoteConfigValue> defaults,
            string cacheKey,
            IRemoteConfigSource source,
            IRemoteConfigSnapshotApplier snapshotApplier,
            bool isCacheEnabled)
        {
            _defaults = defaults;
            _cacheKey = cacheKey;
            _source = source;
            _snapshotApplier = snapshotApplier;
            _isCacheEnabled = isCacheEnabled;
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
                _snapshotApplier,
                _isCacheEnabled);
        }
    }
}
