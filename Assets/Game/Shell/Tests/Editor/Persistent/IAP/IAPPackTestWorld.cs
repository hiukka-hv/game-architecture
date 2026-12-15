using System;
using System.Threading.Tasks;
using Game.Persistent;
using Game.Persistent.IAP;
using Game.Rewards;
using Game.Tests.Rewards;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;
using UnityArchitect.Systems.Time;

namespace Game.Tests.Persistent.IAP
{
    /// <summary>
    /// Player progress in memory with Rewards and three packs: coins_small (no limit), starter (once) and
    /// coins_large with a sale product during <see cref="SaleTime"/>. Dispose after each test.
    /// </summary>
    internal sealed class IAPPackTestWorld : IDisposable
    {
        public static readonly DateTimeOffset SaleTime = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

        private IApplication _application;

        private IAPPackTestWorld()
        {
        }

        public IAPPackCatalog Catalog { get; private set; }
        public GamePlayerProgressService Progress { get; private set; }
        public RewardService Rewards { get; private set; }
        public Wallet Wallet { get; private set; }
        public IAPPackService Packs { get; private set; }
        public TestClock Clock { get; } = new TestClock { UtcNow = SaleTime.AddDays(-10) };

        /// <summary>Opens the guest progress of a world created closed.</summary>
        public Task OpenAsync() => Progress.OpenAsync(new PlayerProgressProfile("environment", "local", "guest",
            PlayerProgressProfileKind.Guest), true);

        /// <param name="open">False leaves the progress closed, so every grant fails.</param>
        public static async Task<IAPPackTestWorld> CreateAsync(bool open = true)
        {
            var world = new IAPPackTestWorld();
            world.Catalog = IAPPackCatalog.Create(
                IAPPack.Create("coins_small", "coins_small", 0, new[] { new RewardEntry("coin", 100) }),
                IAPPack.Create("starter", "starter", 1,
                    new[] { new RewardEntry("coin", 300), new RewardEntry("gem", 5) }),
                IAPPack.Create("coins_large", "coins_large", 0, new[] { new RewardEntry("coin", 1000) },
                    "coins_large_sale", "2026-12-20 00:00", "2026-12-21 00:00"));
            var builder = new ApplicationBuilder();
            var serializer = new RewardServiceTests.Serializer();
            builder.Services.AddSingleton<ISaveStorage>(new RewardServiceTests.MemoryStorage());
            builder.Services.AddSingleton<ISaveSerializer>(serializer);
            builder.Modules.Add(new SaveModule());
            world._application = builder.Build();
            var catalog = new GamePlayerProgressCatalog(serializer, 64 * 1024);
            new RewardsProgressContributor().RegisterDefinitions(catalog);
            new IAPPackProgressContributor().RegisterDefinitions(catalog);
            new AdRemovalRewardHandler().RegisterDefinitions(catalog);
            world.Progress = new GamePlayerProgressService(catalog,
                world._application.Services.GetRequiredService<IVersionedSaveService>());
            if (open)
            {
                await world.OpenAsync();
            }

            world.Rewards = new RewardService(world.Progress, new IRewardHandler[]
            {
                new CurrencyRewardHandler(new[] { "coin", "gem" }), new IAPPackPurchaseHandler(world.Catalog),
                new AdRemovalRewardHandler()
            });
            world.Wallet = new Wallet(world.Progress);
            world.Packs = new IAPPackService(world.Catalog, world.Progress, world.Clock, world.Rewards);
            return world;
        }

        public IAPPackPurchaseProcessor Processor() => new IAPPackPurchaseProcessor(Catalog, Rewards);

        public static IAPPurchaseOrder Order(string orderId, string productId, bool isRestored = false) =>
            new IAPPurchaseOrder(orderId, "transaction-" + orderId, new[] { productId }, "test", "receipt", null,
                isRestored, true);

        public void Dispose()
        {
            Packs?.Dispose();
            _application?.Dispose();
            if (Catalog == null)
            {
                return;
            }

            foreach (IAPPack pack in Catalog.Packs)
            {
                UnityEngine.Object.DestroyImmediate(pack);
            }

            UnityEngine.Object.DestroyImmediate(Catalog);
        }

        public sealed class TestClock : IClock
        {
            public DateTimeOffset UtcNow { get; set; }
            public long UnixTimeMilliseconds => UtcNow.ToUnixTimeMilliseconds();
            public TimeSpan Elapsed => TimeSpan.Zero;
        }
    }
}
