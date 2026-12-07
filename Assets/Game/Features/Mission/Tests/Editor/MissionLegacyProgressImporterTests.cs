using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Game.Gameplay;
using Game.Mission;
using Game.Persistent;
using NUnit.Framework;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;

namespace Game.PlayerProgress.Tests
{
    public sealed class MissionLegacyProgressImporterTests
    {
        private GamePlayerProgressIntegrationTests.Context _context;

        [SetUp]
        public async Task SetUp()
        {
            _context = await MissionProgressFixture.CreateAsync();
            await _context.Legacy.SaveAsync(MissionLegacyProgressImporter.ResultKey,
                new MissionResultData { BestRemainingSeconds = 12, LastSequence = 3 });
            await _context.Save.SaveAsync(MissionLegacyProgressImporter.RewardKey,
                new MissionRewardData { CoinBalance = 75, LastClaimedSequence = 3 }, 1);
            _context.Save.WriteCount = 0;
        }

        [TearDown]
        public async Task TearDown()
        {
            await _context.DisposeAsync();
        }

        [Test]
        public async Task ImportAsync_WhenConfirmed_CommitsPairAndMarkerTogetherAndRetainsOriginals()
        {
            await CreateImporter().ImportAsync(true);
            Assert.That(_context.Save.WriteCount, Is.EqualTo(1));
            await _context.ReopenAsync();
            Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Results).LastSequence, Is.EqualTo(3));
            Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Rewards).CoinBalance, Is.EqualTo(75));
            Assert.That(_context.Owner.Session.Read(LegacyProgressImportData.Definition).Imported, Is.True);
            Assert.That(await _context.Legacy.ExistsAsync(MissionLegacyProgressImporter.ResultKey), Is.True);
            Assert.That(await _context.Legacy.ExistsAsync(MissionLegacyProgressImporter.RewardKey), Is.True);
            await RequireRejectionAsync(true);
        }

        [Test]
        public async Task ImportAsync_WhenNotConfirmed_DoesNotMutate()
        {
            await RequireRejectionAsync(false);
            Assert.That(_context.Save.WriteCount, Is.Zero);
        }

        [Test]
        public async Task ImportAsync_WhenProfileAlreadyUsed_DoesNotOverwriteProgress()
        {
            await _context.SeedMissionAsync(1);
            await RequireRejectionAsync(true);
            Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Results).LastSequence, Is.EqualTo(1));
        }

        [TestCase(1, 5)]
        [TestCase(2, 3)]
        public async Task ImportAsync_WhenInconsistentOrNewerSchema_RejectsWholePair(int schema, long claimed)
        {
            await _context.Save.SaveAsync(MissionLegacyProgressImporter.RewardKey,
                new MissionRewardData { CoinBalance = 75, LastClaimedSequence = claimed }, schema);
            _context.Save.WriteCount = 0;
            await RequireRejectionAsync(true);
            Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Results).LastSequence, Is.Zero);
            Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Rewards).CoinBalance, Is.Zero);
            Assert.That(_context.Owner.Session.Read(LegacyProgressImportData.Definition).Imported, Is.False);
            Assert.That(_context.Save.WriteCount, Is.Zero);
        }

        [Test]
        public async Task ImportAsync_WhenStorageFails_PreservesMarkerAndAllowsExplicitRetry()
        {
            _context.Save.FailWrites = true;
            try
            {
                await CreateImporter().ImportAsync(true);
                Assert.Fail("Storage failure must not report successful import.");
            }
            catch (IOException)
            {
                Assert.That(_context.Owner.Session.Read(LegacyProgressImportData.Definition).Imported, Is.False);
            }
            _context.Save.FailWrites = false;
            await CreateImporter().ImportAsync(true);
            Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Rewards).CoinBalance, Is.EqualTo(75));
        }

        [Test]
        public async Task ImportAsync_WhenLaterImporterFails_DiscardsPreviouslyStagedData()
        {
            var import = new PlayerProgressLegacyImport(
                new IPlayerProgressLegacyImporter[]
                {
                    new MissionLegacyProgressImporter(),
                    new FailingImporter()
                },
                _context.Owner, _context.Legacy, _context.Save);

            try
            {
                await import.ImportAsync(true);
                Assert.Fail("A failing importer must reject the whole draft.");
            }
            catch (IOException exception)
            {
                Assert.That(exception.Message, Is.EqualTo("Legacy data could not be read."));
            }
            Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Results).LastSequence, Is.Zero);
            Assert.That(_context.Owner.Session.Read(LegacyProgressImportData.Definition).Imported, Is.False);
            Assert.That(_context.Save.WriteCount, Is.Zero);
        }

        private sealed class FailingImporter : IPlayerProgressLegacyImporter
        {
            public Task<bool> StageAsync(PlayerProgressDraft draft, ISaveService save,
                IVersionedSaveService versionedSave, CancellationToken cancellationToken = default)
            {
                Assert.That(draft.Read(MissionProgressDefinitions.Results).LastSequence, Is.EqualTo(3));
                throw new IOException("Legacy data could not be read.");
            }
        }

        private PlayerProgressLegacyImport CreateImporter()
        {
            return new PlayerProgressLegacyImport(
                new IPlayerProgressLegacyImporter[] { new MissionLegacyProgressImporter() },
                _context.Owner, _context.Legacy, _context.Save);
        }

        private async Task RequireRejectionAsync(bool confirmed)
        {
            try
            {
                await CreateImporter().ImportAsync(confirmed);
                Assert.Fail("Unsafe import must be rejected.");
            }
            catch (InvalidOperationException)
            {
                // The tests assert preserved state independently of the diagnostic wording.
            }
        }
    }
}
