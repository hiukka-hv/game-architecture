using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Game.Debugging;
using Cysharp.Threading.Tasks;
using Game.Gameplay;
using Game.Persistent;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Save;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;

namespace Game.PlayerProgress.Tests
{
    public sealed class MissionProgressCommitTests
    {
        private GamePlayerProgressIntegrationTests.Context _context;

        [SetUp]
        public async Task SetUp()
        {
            _context = await MissionProgressFixture.CreateAsync();
        }

        [TearDown]
        public async Task TearDown()
        {
            await _context.DisposeAsync();
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void CommitRetry_InvalidAttempts_AreRejected(int attempts)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new MissionCommitRetryConfig(attempts));
            MissionCommitRetryConfig config = new MissionCommitRetryConfig();
            JsonUtility.FromJsonOverwrite("{\"maxAttempts\":" + attempts + "}", config);
            Assert.Throws<ArgumentOutOfRangeException>(() => config.Validate());
            Assert.Throws<ArgumentOutOfRangeException>(() => new MissionResultRepository(_context.Owner, config));
            Assert.Throws<ArgumentOutOfRangeException>(() => new MissionRewardRepository(_context.Owner, config));
        }

        [Test]
        public void CommitRetry_DefaultAndLargePositiveValues_ArePreserved()
        {
            Assert.That(new MissionCommitRetryConfig().MaxAttempts, Is.EqualTo(8));
            Assert.That(new MissionCommitRetryConfig(int.MaxValue).MaxAttempts, Is.EqualTo(int.MaxValue));
        }

        [TestCase(1, false)]
        [TestCase(2, false)]
        [TestCase(2, true)]
        [TestCase(0, false)]
        public async Task Mission_StaleDraft_RespectsCapturedPolicy(int attempts, bool useInstaller)
        {
            MissionCommitRetryConfig config = attempts == 0 ? null : new MissionCommitRetryConfig(attempts);
            GameObject host = null;
            IApplication application = null;
            Task<MissionResult> recording = null;
            Task<PlayerProgressCommitResult> competing = null;
            try
            {
                MissionResultRepository repository;
                if (useInstaller)
                {
                    host = new GameObject("Mission retry composition test");
                    GameplaySceneServiceInstaller installer = host.AddComponent<GameplaySceneServiceInstaller>();
                    JsonUtility.FromJsonOverwrite("{\"commitRetry\":{\"maxAttempts\":2}}", installer);
                    ApplicationBuilder builder = new ApplicationBuilder();
                    builder.Services.AddSingleton<GamePlayerProgressService>(_context.Owner);
                    ((IModule)installer).ConfigureServices(builder.Services);
                    JsonUtility.FromJsonOverwrite("{\"commitRetry\":{\"maxAttempts\":1}}", installer);
                    application = builder.Build();
                    repository = application.Services.GetRequiredService<MissionResultRepository>();
                }
                else
                {
                    repository = new MissionResultRepository(_context.Owner, config);
                    if (config != null)
                    {
                        JsonUtility.FromJsonOverwrite("{\"maxAttempts\":1}", config);
                    }
                }
                PlayerProgressSession session = _context.Owner.Session;
                PlayerProgressDraft draft = session.BeginEdit();
                draft.Set(MissionProgressDefinitions.Results, new MissionResultData { LastSequence = 10 });
                _context.Save.HoldNextWrite();
                competing = _context.Owner.CommitAsync(session, draft, true);
                await _context.Save.WaitForWriteAsync(competing);
                recording = repository.RecordAsync(MissionProgressFixture.CompletedMission());
                Assert.That(recording.IsCompleted, Is.False);
                _context.Save.ReleaseWrite();
                Assert.That((await competing).Success, Is.True);
                if (attempts == 1)
                {
                    await ExpectFailureAsync<InvalidOperationException>(recording);
                }
                else
                {
                    Assert.That((await recording).Sequence, Is.EqualTo(11));
                }
                Assert.That(_context.Save.WriteCount, Is.EqualTo(attempts == 1 ? 1 : 2));
                await _context.ReopenAsync();
                Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Results).LastSequence,
                    Is.EqualTo(attempts == 1 ? 10 : 11));
            }
            finally
            {
                _context.Save.ReleaseWrite();
                if (competing != null) { try { await competing; } catch { } }
                if (recording != null) { try { await recording; } catch { } }
                application?.Dispose();
                if (host != null) { UnityEngine.Object.DestroyImmediate(host); }
            }
        }

        [Test]
        public async Task Reward_Installer_CapturesPolicyBeforeResolution()
        {
            GameObject host = new GameObject("Reward retry composition test");
            try
            {
                GameplaySceneServiceInstaller installer = host.AddComponent<GameplaySceneServiceInstaller>();
                JsonUtility.FromJsonOverwrite("{\"commitRetry\":{\"maxAttempts\":2}}", installer);
                ApplicationBuilder builder = new ApplicationBuilder();
                builder.Services.AddSingleton<GamePlayerProgressService>(_context.Owner);
                ((IModule)installer).ConfigureServices(builder.Services);
                JsonUtility.FromJsonOverwrite("{\"commitRetry\":{\"maxAttempts\":1}}", installer);
                using (IApplication application = builder.Build())
                {
                    await VerifyRewardContentionAsync(
                        application.Services.GetRequiredService<MissionRewardRepository>(), 2, false, false);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [TestCase(1, false, false)]
        [TestCase(2, false, false)]
        [TestCase(2, true, false)]
        [TestCase(2, false, true)]
        [TestCase(0, true, false)]
        public async Task Reward_StaleDraft_PreservesBalanceAndClaimIdentity(
            int attempts, bool alreadyClaimed, bool cancel)
        {
            MissionCommitRetryConfig config = attempts == 0 ? null : new MissionCommitRetryConfig(attempts);
            MissionRewardRepository repository = new MissionRewardRepository(_context.Owner, config);
            if (config != null)
            {
                JsonUtility.FromJsonOverwrite("{\"maxAttempts\":1}", config);
            }
            await VerifyRewardContentionAsync(repository, attempts, alreadyClaimed, cancel);
        }

        private async Task VerifyRewardContentionAsync(MissionRewardRepository repository,
            int attempts, bool alreadyClaimed, bool cancel)
        {
            await _context.SeedMissionAsync(2);
            PlayerProgressSession session = _context.Owner.Session;
            PlayerProgressDraft draft = session.BeginEdit();
            draft.Set(MissionProgressDefinitions.Rewards, new MissionRewardData
            {
                CoinBalance = 10,
                LastClaimedSequence = alreadyClaimed ? 2 : 1
            });
            Task<PlayerProgressCommitResult> competing = null;
            Task<int> claiming = null;
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            using (GamePlayerProgressService.Operation operation = repository.AcquireOperation())
            {
                try
                {
                    _context.Save.HoldNextWrite();
                    competing = _context.Owner.CommitAsync(session, draft, true);
                    await _context.Save.WaitForWriteAsync(competing);
                    claiming = repository.CommitAsync(operation, 2, 5, cancellation.Token);
                    Assert.That(claiming.IsCompleted, Is.False);
                    if (cancel) { cancellation.Cancel(); }
                    _context.Save.ReleaseWrite();
                    Assert.That((await competing).Success, Is.True);
                    if (cancel)
                    {
                        await ExpectFailureAsync<OperationCanceledException>(claiming);
                    }
                    else if (attempts == 1)
                    {
                        await ExpectFailureAsync<InvalidOperationException>(claiming);
                    }
                    else
                    {
                        Assert.That(await claiming, Is.EqualTo(alreadyClaimed ? 10 : 15));
                    }
                }
                finally
                {
                    _context.Save.ReleaseWrite();
                    if (competing != null) { try { await competing; } catch { } }
                    if (claiming != null) { try { await claiming; } catch { } }
                }
            }
            bool credited = attempts != 1 && !alreadyClaimed && !cancel;
            Assert.That(_context.Save.WriteCount, Is.EqualTo(credited ? 2 : 1));
            await _context.ReopenAsync();
            MissionRewardData stored = _context.Owner.Session.Read(MissionProgressDefinitions.Rewards);
            Assert.That(stored.CoinBalance, Is.EqualTo(credited ? 15 : 10));
            Assert.That(stored.LastClaimedSequence, Is.EqualTo(credited || alreadyClaimed ? 2 : 1));
        }

        [Test]
        public async Task Mission_WhenEditedThroughSharedAdapter_UsesUpdatedDataWithoutReloadBinding()
        {
            MissionResultRepository results = new MissionResultRepository(_context.Owner);
            IDebugDataEditor editor = _context.Editors.Find(MissionProgressDefinitions.Results.Id);
            DebugDataSnapshot baseline = await editor.ReadAsync(default);
            DebugDataApplyResult apply = await editor.WriteAsync(baseline,
                baseline.WithValue("BestRemainingSeconds", "42").WithValue("LastSequence", "10"), true, default);
            Assert.That(apply.RuntimeApplied, Is.True);
            MissionResult recorded = await results.RecordAsync(MissionProgressFixture.CompletedMission());
            Assert.That(recorded.Sequence, Is.EqualTo(11));
            Assert.That(recorded.BestRemainingSeconds, Is.EqualTo(42));
            await _context.ReopenAsync();
            Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Results).LastSequence, Is.EqualTo(11));
            Assert.That(await _context.Legacy.ExistsAsync(MissionLegacyProgressImporter.ResultKey), Is.False);
            Assert.That(await _context.Legacy.ExistsAsync(MissionLegacyProgressImporter.RewardKey), Is.False);
        }

        [Test]
        public async Task Mission_WhenSaveFails_DoesNotPublishAndRetryUsesSameSequence()
        {
            MissionResultRepository results = new MissionResultRepository(_context.Owner);
            _context.Save.FailWrites = true;
            try
            {
                await results.RecordAsync(MissionProgressFixture.CompletedMission());
                Assert.Fail("Failed persistence must not be reported as a recorded mission.");
            }
            catch (IOException)
            {
                Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Results).LastSequence, Is.Zero);
            }
            _context.Save.FailWrites = false;
            Assert.That((await results.RecordAsync(MissionProgressFixture.CompletedMission())).Sequence, Is.EqualTo(1));
        }

        private static async Task ExpectFailureAsync<TException>(Task operation)
            where TException : Exception
        {
            try
            {
                await operation;
            }
            catch (TException)
            {
                return;
            }
            Assert.Fail("Expected " + typeof(TException).Name + ".");
        }
    }
}
