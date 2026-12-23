using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Resource;
using UnityEngine;

namespace Game.Gameplay
{
    internal sealed class LevelPrefabCache
    {
        private readonly IResourceService _resources;
        private readonly Slot _next = new Slot("Preloading level '{0}' failed; it will load when played. {1}");
        private readonly Slot _kept = new Slot("Keeping level '{0}' loaded failed; a retry loads it again. {1}");

        public LevelPrefabCache(IResourceService resources)
        {
            _resources = resources;
        }

        // Releasing an attempt drops its instance; without this handle the prefab would unload with it and a retry
        // would load it again. The playing level is already loaded, so keeping it costs no load and no memory.
        public void KeepPlaying(string key)
        {
            if (_resources != null && !string.IsNullOrEmpty(key) && !_kept.Holds(key))
            {
                _kept.Load(_resources, key);
            }
        }

        public void PreloadNext(string key)
        {
            if (_resources != null && !_next.Holds(key))
            {
                _next.Load(_resources, key);
            }
        }

        public void Release()
        {
            _next.Release();
            _kept.Release();
        }

        private sealed class Slot
        {
            private readonly string _failure;
            private IResourceHandle<GameObject> _handle;
            private int _version;

            public Slot(string failure)
            {
                _failure = failure;
            }

            public bool Holds(string key) => _handle != null && _handle.Key == key;

            public void Load(IResourceService resources, string key)
            {
                Release();
                _ = LoadAsync(resources, key, _version);
            }

            public void Release()
            {
                _version++;
                IResourceHandle<GameObject> handle = _handle;
                _handle = null;
                handle?.Release();
            }

            private async Task LoadAsync(IResourceService resources, string key, int version)
            {
                IResourceHandle<GameObject> handle;
                try
                {
                    handle = await resources.LoadAsync<GameObject>(key, CancellationToken.None);
                }
                catch (Exception exception)
                {
                    Debug.LogWarning(string.Format(_failure, key, exception.Message));
                    return;
                }

                if (version != _version)
                {
                    handle.Release();
                    return;
                }

                _handle = handle;
            }
        }
    }
}
