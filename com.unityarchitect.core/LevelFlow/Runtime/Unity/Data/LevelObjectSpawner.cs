using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Resource;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.LevelFlow
{
    /// <summary>Creates level objects by prefab id through the Resource module. Main thread only.</summary>
    public sealed class LevelObjectSpawner
    {
        private readonly IUnityResourceService _resources;
        private readonly LevelPrefabCatalog _catalog;

        public LevelObjectSpawner(IUnityResourceService resources, LevelPrefabCatalog catalog)
        {
            _resources = resources ?? throw new ArgumentNullException(nameof(resources));
            _catalog = catalog ? catalog : throw new ArgumentNullException(nameof(catalog));
        }

        public Task<IUnityResourceInstanceHandle> SpawnAsync(
            string prefabId, Transform parent, CancellationToken cancellationToken)
        {
            if (!_catalog.TryGetKey(prefabId, out string key))
            {
                throw new KeyNotFoundException(
                    $"Prefab id '{prefabId}' is not in the level prefab catalog '{_catalog.name}'.");
            }

            return _resources.InstantiateHandleAsync(key, parent, false, cancellationToken);
        }
    }
}
