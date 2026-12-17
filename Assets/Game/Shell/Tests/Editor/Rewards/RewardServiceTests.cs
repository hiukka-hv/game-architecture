using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using Game.Rewards;
using Game.Tracking;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;
using UnityEngine;

namespace Game.Tests.Rewards
{
    public sealed class RewardServiceTests
    {
        private IApplication _application;
        private GamePlayerProgressService _progress;
        private RewardService _rewards;
        private Wallet _wallet;
        private MemoryStorage _storage;

        // A section the game saved before it had rewards.
        private static readonly PlayerProgressDataDefinition<WalletData> Earlier =
            new PlayerProgressDataDefinition<WalletData>("test.earlier", 1, () => new WalletData(), data => null);
        private readonly List<RewardGrant> _heard = new List<RewardGrant>();

        // NUnit here runs no async SetUp, so every test opens the progress first.
        private async Task OpenAsync(bool withRewards = true)
        {
            var builder = new ApplicationBuilder();
            var serializer = new Serializer();
            _storage = _storage ?? new MemoryStorage();
            builder.Services.AddSingleton<ISaveStorage>(_storage);
            builder.Services.AddSingleton<ISaveSerializer>(serializer);
            builder.Modules.Add(new SaveModule());
            _application = builder.Build();
            var catalog = new GamePlayerProgressCatalog(serializer, 64 * 1024);
            catalog.Register(Earlier);
            if (withRewards)
            {
                new RewardsProgressContributor().RegisterDefinitions(catalog);
            }

            _progress = new GamePlayerProgressService(catalog,
                _application.Services.GetRequiredService<IVersionedSaveService>());
            await _progress.OpenAsync(new PlayerProgressProfile("environment", "local", "guest",
                PlayerProgressProfileKind.Guest), true);
            _rewards = new RewardService(_progress, new IRewardHandler[]
            {
                new CurrencyRewardHandler(new[] { "coin", "gem" }), new CountHandler()
            }, new[] { new Observer(_heard) });
            _wallet = new Wallet(_progress);
        }

        [TearDown]
        public void TearDown()
        {
            _application?.Dispose();
            _storage = null;
            _heard.Clear();
        }

        [Test]
        public async Task Grant_StoresEveryItemAndIsHeard()
        {
            await OpenAsync();
            var grant = new RewardGrant("level_win_1", RewardSource.LevelWin,
                new[] { new RewardItem("coin", 30), new RewardItem("gem", 2), new RewardItem("booster_shuffle", 1) });

            Assert.That(await _rewards.GrantAsync(grant), Is.True);
            Assert.That(_wallet.BalanceOf("coin"), Is.EqualTo(30));
            Assert.That(_wallet.BalanceOf("gem"), Is.EqualTo(2));
            Assert.That(CountHandler.Read(_progress), Is.EqualTo(1));
            Assert.That(_heard, Is.EqualTo(new[] { grant }));
        }

        [Test]
        public async Task Grant_WithAGivenId_PaysOnce()
        {
            await OpenAsync();
            RewardGrant first = new RewardGrant("level_win_2", RewardSource.LevelWin, new[] { new RewardItem("coin", 10) });
            RewardGrant again = new RewardGrant("level_win_2", RewardSource.LevelWin, new[] { new RewardItem("coin", 10) });

            Assert.That(await _rewards.GrantAsync(first), Is.True);
            Assert.That(await _rewards.GrantAsync(again), Is.False);
            Assert.That(_wallet.BalanceOf("coin"), Is.EqualTo(10));
            Assert.That(_heard, Has.Count.EqualTo(1));
            Assert.That(_rewards.WasGranted("level_win_2"), Is.True);
        }

        [Test]
        public async Task Grant_OfAnUnknownKind_ChangesNothing()
        {
            await OpenAsync();
            var grant = RewardGrant.Once(RewardSource.Debug, new[] { new RewardItem("coin", 5), new RewardItem("skin_red", 1) });

            Assert.ThrowsAsync<InvalidOperationException>(() => _rewards.GrantAsync(grant));
            Assert.That(_wallet.BalanceOf("coin"), Is.EqualTo(0), "a grant is stored whole or not at all");
            Assert.That(_rewards.CanGrant("skin_red"), Is.False);
        }

        [Test]
        public async Task SaveFromBeforeRewards_LoadsWithAnEmptyWalletAndTakesGrants()
        {
            await OpenAsync(withRewards: false);
            Assert.That((await _progress.SaveAsync()).Success, Is.True);
            _application.Dispose();

            await OpenAsync();

            Assert.That(_wallet.BalanceOf("coin"), Is.EqualTo(0), "a missing wallet reads as empty");
            Assert.That(_rewards.WasGranted("level_win_1"), Is.False);
            await _rewards.GrantAsync(new RewardGrant("level_win_1", RewardSource.LevelWin,
                new[] { new RewardItem("coin", 5) }));
            Assert.That(_wallet.BalanceOf("coin"), Is.EqualTo(5));
            Assert.That(await _wallet.TrySpendAsync("coin", 5, SpendReason.Use), Is.True);
        }

        [Test]
        public async Task Spend_NeverGoesBelowZero()
        {
            await OpenAsync();
            await _rewards.GrantAsync(RewardGrant.Once(RewardSource.Gift, new[] { new RewardItem("coin", 20) }));

            Assert.That(await _wallet.TrySpendAsync("coin", 15, SpendReason.Use), Is.True);
            Assert.That(await _wallet.TrySpendAsync("coin", 15, SpendReason.Use), Is.False);
            Assert.That(_wallet.BalanceOf("coin"), Is.EqualTo(5));
        }

        [Test]
        public void Items_AndGrants_RejectBadInput()
        {
            Assert.Throws<ArgumentException>(() => new RewardItem("Coin", 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new RewardItem("coin", 0));
            Assert.Throws<ArgumentException>(() => new RewardGrant(" ", RewardSource.Gift, new[] { new RewardItem("coin", 1) }));
            Assert.Throws<ArgumentException>(() => new RewardGrant("x", RewardSource.Gift, new RewardItem[0]));
        }

        [Test]
        public async Task BalanceProperties_ReportOnlyTheKindsTheTrackingConfigNames()
        {
            await OpenAsync();
            await _rewards.GrantAsync(new RewardGrant("gift_1", RewardSource.Gift, new[]
            {
                new RewardItem("coin", 5), new RewardItem("booster_shuffle", 3), new RewardItem("booster_add_slot", 2)
            }));
            TrackingConfig config = ScriptableObject.CreateInstance<TrackingConfig>();
            typeof(TrackingConfig).GetField("resourceNames", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(config, new List<TrackingConfig.ResourceNameRule>
                    { new TrackingConfig.ResourceNameRule("booster_shuffle", "shuffle") });
            var source = new RewardBalanceUserPropertySource(_progress, new IRewardHandler[]
            {
                new CurrencyRewardHandler(new[] { "coin" }), new BalanceHandler()
            }, config);
            var properties = new Dictionary<string, AnalyticsValue>();

            source.Collect(properties);

            Assert.That(properties.Keys, Is.EqualTo(new[] { "balance_shuffle_n" }));
            Assert.That(properties["balance_shuffle_n"], Is.EqualTo(AnalyticsValue.FromInteger(3)));
            Assert.That(config.DescribeResource("booster_shuffle", false), Is.EqualTo(("item", "shuffle")));
            UnityEngine.Object.DestroyImmediate(config);
        }

        [Test]
        public void Ledger_KeepsTheLatestIds()
        {
            var ledger = new RewardLedgerData();
            for (int i = 0; i <= RewardLedgerData.Capacity; i++)
            {
                ledger.Record($"g{i}");
            }

            Assert.That(ledger.RecentGrants, Has.Count.EqualTo(RewardLedgerData.Capacity));
            Assert.That(ledger.Contains("g0"), Is.False);
            Assert.That(ledger.Contains($"g{RewardLedgerData.Capacity}"), Is.True);
        }

        // A feature-owned kind, stored in the wallet under a private key to show a handler writes into the draft.
        private sealed class CountHandler : IRewardHandler
        {
            public bool CanHandle(string kind) => kind.StartsWith("booster_", StringComparison.Ordinal);

            public void Apply(PlayerProgressDraft draft, RewardItem item)
            {
                WalletData wallet = RewardsProgress.WalletOf(draft);
                wallet.Add("_" + item.Kind, item.Amount);
                draft.Set(RewardsProgress.Wallet, wallet);
            }

            public static long Read(GamePlayerProgressService progress) =>
                progress.Session.Read(RewardsProgress.Wallet).BalanceOf("_booster_shuffle");
        }

        // The same storage as CountHandler, also naming its kinds and reading their balance.
        private sealed class BalanceHandler : IRewardHandler, IRewardKindSource, IRewardBalanceSource
        {
            private readonly CountHandler _store = new CountHandler();

            public IEnumerable<string> Kinds => new[] { "booster_shuffle", "booster_add_slot" };

            public bool CanHandle(string kind) => _store.CanHandle(kind);

            public void Apply(PlayerProgressDraft draft, RewardItem item) => _store.Apply(draft, item);

            public long BalanceOf(PlayerProgressSession progress, string kind) =>
                progress.Read(RewardsProgress.Wallet).BalanceOf("_" + kind);
        }

        private sealed class Observer : IRewardGrantObserver
        {
            private readonly List<RewardGrant> _heard;

            public Observer(List<RewardGrant> heard) => _heard = heard;

            public void OnGranted(RewardGrant grant) => _heard.Add(grant);
        }

        internal sealed class Serializer : ISaveSerializer
        {
            public byte[] Serialize<T>(T value) => Encoding.UTF8.GetBytes(JsonUtility.ToJson(value));
            public T Deserialize<T>(byte[] bytes) => JsonUtility.FromJson<T>(Encoding.UTF8.GetString(bytes));
        }

        internal sealed class MemoryStorage : ISaveStorage
        {
            private readonly Dictionary<string, byte[]> _values = new Dictionary<string, byte[]>();

            public Task WriteAsync(string key, byte[] data, CancellationToken cancellationToken = default)
            {
                _values[key] = (byte[])data.Clone();
                return Task.CompletedTask;
            }

            public Task<byte[]> ReadAsync(string key, CancellationToken cancellationToken = default) =>
                TryReadAsync(key, cancellationToken);

            public Task<byte[]> TryReadAsync(string key, CancellationToken cancellationToken = default) =>
                Task.FromResult(_values.TryGetValue(key, out byte[] bytes) ? (byte[])bytes.Clone() : null);

            public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default) =>
                Task.FromResult(_values.ContainsKey(key));

            public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
            {
                _values.Remove(key);
                return Task.CompletedTask;
            }

            public Task DeleteAllAsync(CancellationToken cancellationToken = default)
            {
                _values.Clear();
                return Task.CompletedTask;
            }
        }
    }
}
