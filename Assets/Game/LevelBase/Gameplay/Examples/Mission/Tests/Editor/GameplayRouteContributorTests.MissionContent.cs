using System;
using System.Threading;
using System.Threading.Tasks;
using Game.ApplicationRouting;
using Game.Gameplay;
using Game.Mission;
using Game.PlayerProgress.Tests;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.LevelFlow;
using UnityArchitect.Systems.Resource;

namespace Game.Tests.Gameplay
{
    public sealed partial class GameplayRouteContributorTests
    {
        private const string MissionContentPath = "Assets/Game/LevelBase/Gameplay/Examples/Mission/Configs/MissionModeConfig.asset";
        private const string MissionContentAddress = "MissionModeConfig";

        [Test]
        public async Task Level_WhenMissionSucceeds_OpensTheNextLevelAndEndsAfterTheLast()
        {
            GameplayConfig config = LoadConfig();
            GameplayRouteContributor contributor = CreateContributor(
                config, new RecordingUnityResourceService());
            Attach(contributor);
            IApplicationRouteLease lease = await contributor.PrepareAsync(config.Route);

            Mission.MissionSnapshotChannel.Raise(new MissionSnapshot(3, 3, 5f, false, true, true));
            await Task.Yield();

            Assert.That(contributor.State, Is.EqualTo(LevelFlowState.Won));
            Assert.That(contributor.HasNext, Is.True);
            Assert.That(await contributor.NextAsync(), Is.True);
            Assert.That(contributor.State, Is.EqualTo(LevelFlowState.Playing));
            Assert.That(contributor.LevelNumber, Is.EqualTo(2));

            Mission.MissionSnapshotChannel.Raise(new MissionSnapshot(3, 3, 5f, false, true, true));
            await Task.Yield();

            Assert.That(contributor.State, Is.EqualTo(LevelFlowState.Won));
            Assert.That(contributor.HasNext, Is.False, "The example ships two levels.");
            Assert.That(await contributor.NextAsync(), Is.False);
            await lease.ReleaseAsync();
        }

        [Test]
        public async Task MissionContentLoader_ServesTheContentUntilItsLeaseIsReleased()
        {
            GameplayConfig config = LoadConfig();
            var content = AssetDatabase.LoadAssetAtPath<MissionModeConfig>(MissionContentPath);
            var resources = new RecordingContentResources(content);
            var progress = await MissionProgressFixture.CreateAsync();
            try
            {
                var loader = new MissionContentLoader(config, ContentApplication(config, resources, progress.Owner),
                    MissionContentAddress, new MissionCommitRetryConfig());

                Assert.That(loader.AppliesTo(config.Route), Is.True);
                Assert.Throws<InvalidOperationException>(() => loader.Require<MissionModeConfig>());

                IApplicationRouteLease lease = await loader.LoadContentAsync(config.Route);

                Assert.That(resources.LastKey, Is.EqualTo(MissionContentAddress));
                Assert.That(loader.Require<MissionModeConfig>(), Is.SameAs(content));
                Assert.That(loader.Require<MissionSessionFactory>(), Is.Not.Null);
                await lease.ReleaseAsync();
                await lease.ReleaseAsync();
                Assert.That(loader.IsLoaded, Is.False);
                Assert.That(resources.ReleaseCount, Is.EqualTo(1), "The content handle is released once.");
            }
            finally
            {
                await progress.DisposeAsync();
            }
        }

        [Test]
        public async Task MissionContentLoader_WhenContentIsInvalid_ReleasesItAndServesNothing()
        {
            GameplayConfig config = LoadConfig();
            var broken = ScriptableObject.CreateInstance<MissionModeConfig>();
            _assets.Add(broken);
            var resources = new RecordingContentResources(broken);
            var loader = new MissionContentLoader(config, ContentApplication(config, resources, null),
                MissionContentAddress, new MissionCommitRetryConfig());

            await AsyncAssert.ThrowsAsync<InvalidOperationException>(
                async () => await loader.LoadContentAsync(config.Route));

            Assert.That(loader.IsLoaded, Is.False);
            Assert.That(resources.ReleaseCount, Is.EqualTo(1));
        }

        private IServiceProvider ContentApplication(
            GameplayConfig config, IResourceService resources, Game.Persistent.GamePlayerProgressService progress)
        {
            var pool = new RecordingGameObjectPoolService();
            _pools.Add(pool);
            return new GameplayServices(null, resources, new RecordingInputService(config), pool,
                new RecordingLifecycle(), new RecordingScheduler(), new RecordingGameClock(), new RecordingDispatcher(),
                progress, new global::Game.Tests.Mission.MissionPresenterLifecycleTests.RecordingAdvertisingService());
        }

        private sealed class RecordingContentResources : IResourceService
        {
            private readonly ScriptableObject _content;

            public RecordingContentResources(ScriptableObject content) => _content = content;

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
