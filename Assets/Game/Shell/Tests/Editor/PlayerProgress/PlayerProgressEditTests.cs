using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using Game.Rewards;
using Game.Tests.Rewards;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;

namespace Game.Tests.PlayerProgress
{
    [Timeout(5000)]
    public sealed class PlayerProgressEditTests
    {
        private IApplication _application;
        private GamePlayerProgressService _progress;

        [TearDown]
        public void TearDown() => _application?.Dispose();

        [Test]
        public async Task Run_WhenAnotherSaveLandsFirst_RunsAgainOnTheNewerData()
        {
            await OpenAsync();
            Task<PlayerProgressCommitResult> other = null;
            int runs = 0;

            bool saved = await PlayerProgressEdit.RunAsync(_progress, draft =>
            {
                runs++;
                Add(draft, "coin");
                if (other == null)
                {
                    PlayerProgressDraft faster = _progress.Session.BeginEdit();
                    Add(faster, "gem");
                    other = _progress.Session.CommitAsync(faster, true);
                }

                return true;
            }, CancellationToken.None);

            Assert.That((await other).Success, Is.True);
            Assert.That(saved, Is.True);
            Assert.That(runs, Is.EqualTo(2));
            WalletData wallet = _progress.Session.Read(RewardsProgress.Wallet);
            Assert.That(wallet.BalanceOf("coin"), Is.EqualTo(1));
            Assert.That(wallet.BalanceOf("gem"), Is.EqualTo(1));
        }

        [Test]
        public async Task Run_WhenTheEditDeclines_LeavesProgressAsItIs()
        {
            await OpenAsync();
            long revision = _progress.Session.Revision;

            Assert.That(await PlayerProgressEdit.RunAsync(_progress, _ => false, CancellationToken.None), Is.False);
            Assert.That(_progress.Session.Revision, Is.EqualTo(revision));
        }

        private static void Add(PlayerProgressDraft draft, string kind)
        {
            WalletData wallet = RewardsProgress.WalletOf(draft);
            wallet.Add(kind, 1);
            draft.Set(RewardsProgress.Wallet, wallet);
        }

        private async Task OpenAsync()
        {
            var serializer = new RewardServiceTests.Serializer();
            var builder = new ApplicationBuilder();
            builder.Services.AddSingleton<ISaveStorage>(new RewardServiceTests.MemoryStorage());
            builder.Services.AddSingleton<ISaveSerializer>(serializer);
            builder.Modules.Add(new SaveModule());
            _application = builder.Build();
            var catalog = new GamePlayerProgressCatalog(serializer, 64 * 1024);
            new RewardsProgressContributor().RegisterDefinitions(catalog);
            _progress = new GamePlayerProgressService(catalog,
                _application.Services.GetRequiredService<IVersionedSaveService>());
            await _progress.OpenAsync(new PlayerProgressProfile("environment", "local", "guest",
                PlayerProgressProfileKind.Guest), true);
        }
    }
}
