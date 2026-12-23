using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Game.Gameplay;
using Game.Persistent;
using Game.Rewards;
using Game.Tests.Rewards;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.LevelFlow;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Tests.Gameplay
{
    [Timeout(5000)]
    public sealed class LevelCampaignSaveTests
    {
        private const string Mode = "save-test";

        private IApplication _application;
        private LevelCatalog _catalog;

        [TearDown]
        public void TearDown()
        {
            _application?.Dispose();
            Object.DestroyImmediate(_catalog);
        }

        [Test]
        public async Task Win_WhenAnotherSaveLandsFirst_IsSavedToo()
        {
            var storage = new HeldStorage();
            GamePlayerProgressService progress = await OpenAsync(storage);
            _catalog = Catalog("a", "b", "c");
            var campaign = new LevelCampaign(Mode, _catalog, progress);
            storage.Gate = new TaskCompletionSource<bool>();
            PlayerProgressDraft other = progress.Session.BeginEdit();
            WalletData wallet = RewardsProgress.WalletOf(other);
            wallet.Add("coin", 5);
            other.Set(RewardsProgress.Wallet, wallet);

            Task<PlayerProgressCommitResult> first = progress.Session.CommitAsync(other, true);
            Task<LevelSelection> win = campaign.CommitWinAsync(Run(campaign.Preview(1)), CancellationToken.None);
            storage.Gate.SetResult(true);

            Assert.That((await first).Success, Is.True);
            Assert.That((await win).Number, Is.EqualTo(2));
            Assert.That(LevelCampaign.CompletedOf(Mode, progress), Is.EqualTo(1));
            Assert.That(progress.Session.Read(RewardsProgress.Wallet).BalanceOf("coin"), Is.EqualTo(5));
        }

        private async Task<GamePlayerProgressService> OpenAsync(ISaveStorage storage)
        {
            var serializer = new RewardServiceTests.Serializer();
            var builder = new ApplicationBuilder();
            builder.Services.AddSingleton(storage);
            builder.Services.AddSingleton<ISaveSerializer>(serializer);
            builder.Modules.Add(new SaveModule());
            _application = builder.Build();
            var catalog = new GamePlayerProgressCatalog(serializer, 64 * 1024);
            new RewardsProgressContributor().RegisterDefinitions(catalog);
            catalog.Register(LevelCampaign.DefinitionFor(Mode));
            var progress = new GamePlayerProgressService(catalog,
                _application.Services.GetRequiredService<IVersionedSaveService>());
            await progress.OpenAsync(new PlayerProgressProfile("environment", "local", "guest",
                PlayerProgressProfileKind.Guest), true);
            return progress;
        }

        private static LevelCatalog Catalog(params string[] levels)
        {
            LevelCatalog catalog = ScriptableObject.CreateInstance<LevelCatalog>();
            var serialized = new SerializedObject(catalog);
            SerializedProperty list = serialized.FindProperty("levels");
            list.arraySize = levels.Length;
            for (int i = 0; i < levels.Length; i++)
            {
                list.GetArrayElementAtIndex(i).stringValue = levels[i];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            return catalog;
        }

        private static LevelRun Run(LevelSelection selection) =>
            (LevelRun)Activator.CreateInstance(typeof(LevelRun), BindingFlags.Instance | BindingFlags.NonPublic, null,
                new object[] { selection }, null);

        // Holds writes until the gate opens, so a second save starts while the first is still running.
        private sealed class HeldStorage : ISaveStorage
        {
            private readonly RewardServiceTests.MemoryStorage _storage = new RewardServiceTests.MemoryStorage();

            public TaskCompletionSource<bool> Gate { get; set; }

            public async Task WriteAsync(string key, byte[] data, CancellationToken cancellationToken = default)
            {
                if (Gate != null)
                {
                    await Gate.Task;
                }

                await _storage.WriteAsync(key, data, cancellationToken);
            }

            public Task<byte[]> ReadAsync(string key, CancellationToken cancellationToken = default) =>
                _storage.ReadAsync(key, cancellationToken);

            public Task<byte[]> TryReadAsync(string key, CancellationToken cancellationToken = default) =>
                _storage.TryReadAsync(key, cancellationToken);

            public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default) =>
                _storage.ExistsAsync(key, cancellationToken);

            public Task DeleteAsync(string key, CancellationToken cancellationToken = default) =>
                _storage.DeleteAsync(key, cancellationToken);

            public Task DeleteAllAsync(CancellationToken cancellationToken = default) =>
                _storage.DeleteAllAsync(cancellationToken);
        }
    }
}
