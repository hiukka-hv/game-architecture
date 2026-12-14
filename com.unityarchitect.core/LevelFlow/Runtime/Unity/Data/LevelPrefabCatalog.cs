using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace UnityArchitect.Platforms.Unity.LevelFlow
{
    /// <summary>
    /// Maps a textual prefab id, which level JSON stores, to an Addressable prefab. Edit it in the Inspector.
    /// </summary>
    [CreateAssetMenu(menuName = "Unity Architect/Level Flow/Level Prefab Catalog", fileName = "LevelPrefabCatalog")]
    public sealed class LevelPrefabCatalog : ScriptableObject
    {
        [SerializeField] private Entry[] entries = Array.Empty<Entry>();
        private Dictionary<string, string> _keys;

        public bool TryGetKey(string prefabId, out string key)
        {
            _keys ??= BuildKeys();
            return _keys.TryGetValue(prefabId ?? string.Empty, out key);
        }

        private void OnValidate()
        {
            _keys = null;
        }

        private Dictionary<string, string> BuildKeys()
        {
            var keys = new Dictionary<string, string>();
            foreach (Entry entry in entries)
            {
                if (string.IsNullOrWhiteSpace(entry.prefabId) || entry.prefab == null
                    || string.IsNullOrEmpty(entry.prefab.AssetGUID))
                {
                    throw new InvalidOperationException($"'{name}' has an entry without a prefab id or prefab.");
                }

                if (!keys.TryAdd(entry.prefabId, entry.prefab.AssetGUID))
                {
                    throw new InvalidOperationException($"'{name}' lists prefab id '{entry.prefabId}' twice.");
                }
            }

            return keys;
        }

        [Serializable]
        private struct Entry
        {
            public string prefabId;
            public AssetReferenceGameObject prefab;
        }
    }
}
