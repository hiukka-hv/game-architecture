using System;
using System.Threading;
using System.Threading.Tasks;
using Game.ApplicationRouting;
using Game.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Resource;

namespace Game.Tests.Gameplay
{
    /// <summary>The gameplay route content: loaded with the route, served while it is open, released after it.</summary>
    public sealed partial class GameplayRouteContributorTests
    {
        private const string ContentPath = "Assets/Game/Features/Gameplay/Configs/GameplayContent.asset";

        [Test]
        public async Task ContentLoader_ServesTheContentUntilItsLeaseIsReleased()
        {
            GameplayConfig config = LoadConfig();
            var content = AssetDatabase.LoadAssetAtPath<GameplayContent>(ContentPath);
            var resources = new RecordingContentResources(content);
            var loader = new GameplayContentLoader(config, ContentApplication(config, resources));

            Assert.That(loader.AppliesTo(config.Route), Is.True);
            Assert.Throws<InvalidOperationException>(() => loader.Require<MissionModeConfig>());

            IApplicationRouteLease lease = await loader.LoadContentAsync(config.Route);

            Assert.That(resources.LastKey, Is.EqualTo(config.ContentAddress));
            Assert.That(loader.Content, Is.SameAs(content));
            Assert.That(loader.Require<MissionModeConfig>(), Is.SameAs(content.Mission));
            Assert.That(loader.Require<MissionSessionFactory>(), Is.Not.Null);
            await lease.ReleaseAsync();
            await lease.ReleaseAsync();
            Assert.That(loader.IsLoaded, Is.False);
            Assert.That(resources.ReleaseCount, Is.EqualTo(1), "The content handle is released once.");
        }

        [Test]
        public async Task ContentLoader_WhenContentIsInvalid_ReleasesItAndServesNothing()
        {
            GameplayConfig config = LoadConfig();
            var broken = ScriptableObject.CreateInstance<GameplayContent>();
            _assets.Add(broken);
            var resources = new RecordingContentResources(broken);
            var loader = new GameplayContentLoader(config, ContentApplication(config, resources));

            await AsyncAssert.ThrowsAsync<InvalidOperationException>(
                async () => await loader.LoadContentAsync(config.Route));

            Assert.That(loader.IsLoaded, Is.False);
            Assert.That(resources.ReleaseCount, Is.EqualTo(1));
        }

        private IServiceProvider ContentApplication(GameplayConfig config, IResourceService resources)
        {
            var pool = new RecordingGameObjectPoolService();
            _pools.Add(pool);
            return new GameplayServices(null, resources, new RecordingInputService(config), pool,
                new RecordingLifecycle(), new RecordingScheduler(), new RecordingGameClock(), new RecordingDispatcher());
        }

        private sealed class RecordingContentResources : IResourceService
        {
            private readonly GameplayContent _content;

            public RecordingContentResources(GameplayContent content) => _content = content;

            public string LastKey { get; private set; }
            public int ReleaseCount { get; private set; }

            public Task<IResourceHandle<TResource>> LoadAsync<TResource>(
                string key, CancellationToken cancellationToken = default)
            {
                LastKey = key;
                return Task.FromResult<IResourceHandle<TResource>>(
                    new Handle<TResource>(key, (TResource)(object)_content, () => ReleaseCount++));
            }

            public Task<bool> ExistsAsync<TResource>(string key, CancellationToken cancellationToken = default) =>
                Task.FromResult(true);

            private sealed class Handle<TResource> : IResourceHandle<TResource>
            {
                private readonly Action _onRelease;

                public Handle(string key, TResource value, Action onRelease)
                {
                    Key = key;
                    Value = value;
                    _onRelease = onRelease;
                }

                public string Key { get; }
                public Type ResourceType => typeof(TResource);
                public bool IsReleased { get; private set; }
                public TResource Value { get; }
                object IResourceHandle.Value => Value;

                public void Release()
                {
                    if (!IsReleased)
                    {
                        IsReleased = true;
                        _onRelease();
                    }
                }

                public void Dispose() => Release();
            }
        }
    }
}
