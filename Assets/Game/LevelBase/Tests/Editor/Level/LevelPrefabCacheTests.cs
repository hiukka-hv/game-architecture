using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Game.Gameplay;
using NUnit.Framework;
using UnityArchitect.Systems.Resource;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests.Gameplay
{
    public sealed class LevelPrefabCacheTests
    {
        [Test]
        public void Cache_LoadsEachLevelOnceAndReleasesBoth()
        {
            var loads = new Loads();
            var cache = new LevelPrefabCache(loads);

            cache.KeepPlaying("a");
            cache.KeepPlaying("a");
            cache.PreloadNext("b");
            cache.PreloadNext("b");
            Assert.That(loads.Loaded, Is.EqualTo(new[] { "a", "b" }));

            cache.Release();
            Assert.That(loads.Handles.All(handle => handle.IsReleased), Is.True);
        }

        [Test]
        public void PreloadNext_ReleasesTheLevelItReplaces()
        {
            var loads = new Loads();
            var cache = new LevelPrefabCache(loads);

            cache.PreloadNext("b");
            cache.PreloadNext("c");

            Assert.That(loads.Handles[0].IsReleased, Is.True);
            Assert.That(loads.Handles[1].IsReleased, Is.False);
        }

        [Test]
        public void Cache_WithoutResourcesOrKeyLoadsNothing()
        {
            var loads = new Loads();
            new LevelPrefabCache(loads).KeepPlaying(string.Empty);
            var empty = new LevelPrefabCache(null);
            empty.KeepPlaying("a");
            empty.PreloadNext("b");
            empty.Release();

            Assert.That(loads.Loaded, Is.Empty);
        }

        [Test]
        public void FailedLoad_WarnsAndKeepsNothing()
        {
            var loads = new Loads { Fail = true };
            var cache = new LevelPrefabCache(loads);

            LogAssert.Expect(LogType.Warning, new Regex("Preloading level 'b' failed; it will load when played."));
            cache.PreloadNext("b");
            cache.PreloadNext("b");

            Assert.That(loads.Loaded, Is.EqualTo(new[] { "b", "b" }));
        }

        private sealed class Loads : IResourceService
        {
            public bool Fail { get; set; }
            public List<string> Loaded { get; } = new List<string>();
            public List<Handle> Handles { get; } = new List<Handle>();

            public Task<bool> ExistsAsync<TResource>(string key, CancellationToken cancellationToken = default) =>
                Task.FromResult(true);

            public Task<IResourceHandle<TResource>> LoadAsync<TResource>(string key,
                CancellationToken cancellationToken = default)
            {
                Loaded.Add(key);
                if (Fail)
                {
                    Fail = false;
                    return Task.FromException<IResourceHandle<TResource>>(new InvalidOperationException("missing"));
                }

                var handle = new Handle(key);
                Handles.Add(handle);
                return Task.FromResult((IResourceHandle<TResource>)(object)handle);
            }
        }

        private sealed class Handle : IResourceHandle<GameObject>
        {
            public Handle(string key) => Key = key;

            public string Key { get; }
            public Type ResourceType => typeof(GameObject);
            public bool IsReleased { get; private set; }
            public GameObject Value => null;
            object IResourceHandle.Value => Value;

            public void Release() => IsReleased = true;

            public void Dispose() => Release();
        }
    }
}
