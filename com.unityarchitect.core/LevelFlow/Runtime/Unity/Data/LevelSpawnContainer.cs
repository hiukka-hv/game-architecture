using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Resource;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.LevelFlow
{
    /// <summary>
    /// Owns the objects a level creates from prefab ids. It stores each child's prefab id, local transform and
    /// own level data, and recreates them on import. Call <see cref="Initialize"/> before spawning. Main thread
    /// only; releases its children when destroyed.
    /// </summary>
    [AddComponentMenu("Unity Architect/Level Flow/Level Spawn Container")]
    public sealed class LevelSpawnContainer : MonoBehaviour, ILevelDataContainer
    {
        private readonly List<Child> _children = new List<Child>();
        private LevelObjectSpawner _spawner;

        public string DataKey
        {
            get
            {
                LevelObjectId objectId = GetComponent<LevelObjectId>();
                return objectId ? $"{objectId.Id}:{nameof(LevelSpawnContainer)}" : nameof(LevelSpawnContainer);
            }
        }

        public void Initialize(LevelObjectSpawner spawner)
        {
            _spawner = spawner ?? throw new ArgumentNullException(nameof(spawner));
        }

        public async Task<GameObject> SpawnAsync(string prefabId, CancellationToken cancellationToken)
        {
            IUnityResourceInstanceHandle handle = await Spawner().SpawnAsync(prefabId, transform, cancellationToken);
            _children.Add(new Child(prefabId, handle));
            return handle.Instance;
        }

        public void Clear()
        {
            foreach (Child child in _children)
            {
                child.Handle.Release();
            }

            _children.Clear();
        }

        public string Capture()
        {
            var data = new ContainerData();
            foreach (Child child in _children)
            {
                if (child.Handle.Instance == null)
                {
                    continue;
                }

                Transform childTransform = child.Handle.Instance.transform;
                data.children.Add(new ChildData
                {
                    prefabId = child.PrefabId,
                    localPosition = childTransform.localPosition,
                    localRotation = childTransform.localRotation,
                    localScale = childTransform.localScale,
                    data = LevelData.Export(child.Handle.Instance),
                });
            }

            return JsonUtility.ToJson(data);
        }

        public async Task RestoreAsync(string json, CancellationToken cancellationToken)
        {
            ContainerData data = JsonUtility.FromJson<ContainerData>(json)
                ?? throw new InvalidOperationException($"'{DataKey}' received empty level data.");
            Clear();
            var errors = new List<string>();
            foreach (ChildData entry in data.children)
            {
                try
                {
                    GameObject instance = await SpawnAsync(entry.prefabId, cancellationToken);
                    instance.transform.SetLocalPositionAndRotation(entry.localPosition, entry.localRotation);
                    instance.transform.localScale = entry.localScale;
                    LevelDataImportResult result = await LevelData.ImportAsync(instance, entry.data, cancellationToken);
                    errors.AddRange(result.Errors.ConvertAll(error => $"{entry.prefabId}/{error}"));
                }
                catch (KeyNotFoundException exception)
                {
                    errors.Add(exception.Message);
                }
            }

            if (errors.Count > 0)
            {
                throw new InvalidOperationException(string.Join("; ", errors));
            }
        }

        private void OnDestroy()
        {
            Clear();
        }

        private LevelObjectSpawner Spawner()
        {
            return _spawner ?? throw new InvalidOperationException(
                $"{nameof(LevelSpawnContainer)} on '{name}' was not initialized with a spawner.");
        }

        private readonly struct Child
        {
            public Child(string prefabId, IUnityResourceInstanceHandle handle)
            {
                PrefabId = prefabId;
                Handle = handle;
            }

            public string PrefabId { get; }
            public IUnityResourceInstanceHandle Handle { get; }
        }

        [Serializable]
        private sealed class ContainerData
        {
            public List<ChildData> children = new List<ChildData>();
        }

        [Serializable]
        private sealed class ChildData
        {
            public string prefabId;
            public Vector3 localPosition;
            public Quaternion localRotation = Quaternion.identity;
            public Vector3 localScale = Vector3.one;
            public string data;
        }
    }
}
