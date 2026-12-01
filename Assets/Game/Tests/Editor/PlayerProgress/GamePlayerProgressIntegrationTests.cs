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
    public sealed class GamePlayerProgressIntegrationTests
    {
        private Context _context;

        [SetUp]
        public async Task SetUp()
        {
            _context = await Context.CreateAsync();
        }

        [TearDown]
        public async Task TearDown()
        {
            await _context.DisposeAsync();
        }

        [Test]
        public async Task Shutdown_WhenOperationAdmitted_DrainsBeforeClosingAndRejectsNewOperations()
        {
            PlayerProgressSession session = _context.Owner.Session;
            GamePlayerProgressService.Operation operation = _context.Owner.AcquireOperation(session);
            Task first = _context.Owner.ShutdownAsync().AsTask();
            Task second = _context.Owner.ShutdownAsync().AsTask();
            try
            {
                Assert.That(first.IsCompleted, Is.False);
                Assert.That(second.IsCompleted, Is.False);
                Assert.Throws<InvalidOperationException>(() => _context.Owner.AcquireOperation(session));
                PlayerProgressDraft draft = session.BeginEdit();
                draft.Set(MissionProgressDefinitions.Results, new MissionResultData { LastSequence = 6 });
                Assert.That((await operation.CommitAsync(draft, true)).Success, Is.True);
            }
            finally
            {
                operation.Dispose();
                await Task.WhenAll(first, second);
            }
            Assert.That(_context.Owner.IsOpen, Is.False);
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
                recording = repository.RecordAsync(CompletedMission());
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
            await _context.SeedAsync(2);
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
            MissionResult recorded = await results.RecordAsync(CompletedMission());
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
                await results.RecordAsync(CompletedMission());
                Assert.Fail("Failed persistence must not be reported as a recorded mission.");
            }
            catch (IOException)
            {
                Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Results).LastSequence, Is.Zero);
            }
            _context.Save.FailWrites = false;
            Assert.That((await results.RecordAsync(CompletedMission())).Sequence, Is.EqualTo(1));
        }

        [Test]
        public async Task SaveAsync_WhenOperationActiveOrStopped_RejectsWithoutWriting()
        {
            using (GamePlayerProgressService.Operation operation =
                _context.Owner.AcquireOperation(_context.Owner.Session))
            {
                try
                {
                    await _context.Owner.SaveAsync();
                    Assert.Fail("An active progress operation must prevent a manual save.");
                }
                catch (InvalidOperationException)
                {
                    Assert.That(_context.Save.WriteCount, Is.Zero);
                }
            }
            Assert.That((await _context.Owner.SaveAsync()).Success, Is.True);
            await _context.Owner.ShutdownAsync();
            try
            {
                await _context.Owner.SaveAsync();
                Assert.Fail("A stopped owner must reject manual save.");
            }
            catch (InvalidOperationException)
            {
                Assert.That(_context.Save.WriteCount, Is.Zero);
            }
        }

        [Test]
        public async Task SaveAsync_WhenCancelledBeforeStart_PreservesDirtyRuntimeAndReleasesOwnership()
        {
            PlayerProgressSession session = _context.Owner.Session;
            PlayerProgressDraft draft = session.BeginEdit();
            draft.Set(MissionProgressDefinitions.Results, new MissionResultData { LastSequence = 5 });
            await _context.Owner.CommitAsync(session, draft, false);
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                source.Cancel();
                try
                {
                    await _context.Owner.SaveAsync(source.Token);
                    Assert.Fail("A cancelled request must not save.");
                }
                catch (OperationCanceledException)
                {
                    Assert.That(session.IsDirty, Is.True);
                    Assert.That(_context.Save.WriteCount, Is.Zero);
                    Assert.That(_context.Owner.CanEditData, Is.True);
                }
            }
            Assert.That((await _context.Owner.SaveAsync()).Success, Is.True);
            Assert.That(session.IsDirty, Is.False);
        }

        [TestCase(PlayerProgressUploadState.Prepared)]
        [TestCase(PlayerProgressUploadState.MayHaveSubmitted)]
        [TestCase(PlayerProgressUploadState.PayloadObserved)]
        public async Task PendingUpload_WhenUnityFileReopened_PreservesExactBytesAndNewerProgress(
            PlayerProgressUploadState state)
        {
            await _context.UsePlayerProfileAsync();
            PlayerProgressSession session = _context.Owner.Session;
            byte[] envelope = Encoding.UTF8.GetBytes("{\"text\":\"Tiến trình 😀\",\"revision\":1}");
            PlayerProgressPendingUpload prepared = await PrepareAsync(session, envelope);
            PlayerProgressUploadSubmission submission = null;
            if (state != PlayerProgressUploadState.Prepared)
            {
                submission = await session.BeginUploadSubmissionAsync(prepared);
                Assert.That(submission.TryAcquireSend(out _), Is.True);
                if (state == PlayerProgressUploadState.PayloadObserved)
                {
                    await session.ObserveUploadAsync(prepared.OperationId, Reference(prepared));
                }
            }
            await _context.SeedAsync(9);
            Assert.That(_context.ReadProfileFile().Length, Is.GreaterThan(0));
            await _context.ReopenAsync();
            PlayerProgressSession restored = _context.Owner.Session;
            PlayerProgressPendingUpload pending = restored.DurableCheckpoint.PendingUpload;
            Assert.That(pending, Is.Not.Null);
            Assert.That(pending.State, Is.EqualTo(state));
            Assert.That(pending.ProfileKey, Is.EqualTo(prepared.ProfileKey));
            Assert.That(pending.CandidateId, Is.EqualTo(prepared.CandidateId));
            Assert.That(pending.OperationId, Is.EqualTo(prepared.OperationId));
            Assert.That(pending.SnapshotId, Is.EqualTo(prepared.SnapshotId));
            Assert.That(pending.Revision, Is.EqualTo(prepared.Revision));
            Assert.That(pending.ContentHash, Is.EqualTo(prepared.ContentHash));
            Assert.That(pending.CopyEnvelope(), Is.EqualTo(envelope));
            Assert.That(pending.ExpectedReference, Is.Null);
            Assert.That(restored.Read(MissionProgressDefinitions.Results).LastSequence, Is.EqualTo(9));
            await ExpectFailure<InvalidOperationException>(restored.BeginUploadSubmissionAsync(pending));
            await ExpectFailure<InvalidOperationException>(restored.AcknowledgeUploadAsync(submission,
                prepared.OperationId, Reference(prepared)));
            await _context.SeedAsync(10);
            await _context.ReopenAsync();
            Assert.That(_context.Owner.Session.DurableCheckpoint.PendingUpload.CopyEnvelope(), Is.EqualTo(envelope));
            Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Results).LastSequence, Is.EqualTo(10));
        }

        [Test]
        public async Task PendingUpdate_WhenUnityFileReopened_PreservesCompleteExpectedReference()
        {
            await _context.UsePlayerProfileAsync();
            PlayerProgressSession session = _context.Owner.Session;
            PlayerProgressPendingUpload first = await PrepareAsync(session, Encoding.UTF8.GetBytes("first"));
            PlayerProgressUploadSubmission submission = await session.BeginUploadSubmissionAsync(first);
            Assert.That(submission.TryAcquireSend(out _), Is.True);
            PlayerProgressCloudReference baseline = Reference(first);
            // Simulated settled completion exercises local persistence only; no provider request is made.
            await session.AcknowledgeUploadAsync(submission, first.OperationId, baseline);
            await _context.SeedAsync(2);
            PlayerProgressPendingUpload update = await session.PrepareUploadAsync(session.DurableCheckpoint,
                first.CandidateId, Guid.NewGuid().ToString("N"), Encoding.UTF8.GetBytes("second"), baseline);
            await session.BeginUploadSubmissionAsync(update);
            await _context.SeedAsync(3);
            await _context.ReopenAsync();
            PlayerProgressCheckpoint restored = _context.Owner.Session.DurableCheckpoint;
            Assert.That(restored.PendingUpload.IsCreate, Is.False);
            Assert.That(restored.PendingUpload.State, Is.EqualTo(PlayerProgressUploadState.MayHaveSubmitted));
            Assert.That(restored.PendingUpload.CopyEnvelope(), Is.EqualTo(Encoding.UTF8.GetBytes("second")));
            AssertReference(restored.CloudReference, baseline);
            AssertReference(restored.PendingUpload.ExpectedReference, baseline);
            Assert.That(restored.AcknowledgedRevision, Is.EqualTo(first.Revision));
            Assert.That(restored.PendingUpload.Revision, Is.EqualTo(update.Revision));
            Assert.That(restored.Revision, Is.GreaterThan(update.Revision));
            await ExpectFailure<InvalidOperationException>(
                _context.Owner.Session.BeginUploadSubmissionAsync(restored.PendingUpload));
        }

        [Test]
        public async Task AcknowledgeUploadAsync_WhenLocalWriteFails_PreservesUnresolvedIntentOnDisk()
        {
            await _context.UsePlayerProfileAsync();
            PlayerProgressSession session = _context.Owner.Session;
            PlayerProgressPendingUpload upload = await PrepareAsync(session, Encoding.UTF8.GetBytes("pending"));
            PlayerProgressUploadSubmission submission = await session.BeginUploadSubmissionAsync(upload);
            Assert.That(submission.TryAcquireSend(out _), Is.True);
            await _context.SeedAsync(7);
            byte[] before = _context.ReadProfileFile();
            _context.Save.FailWrites = true;
            try
            {
                await ExpectFailure<IOException>(session.AcknowledgeUploadAsync(submission,
                    upload.OperationId, Reference(upload)));
            }
            finally
            {
                _context.Save.FailWrites = false;
            }
            Assert.That(_context.ReadProfileFile(), Is.EqualTo(before));
            await _context.ReopenAsync();
            PlayerProgressCheckpoint restored = _context.Owner.Session.DurableCheckpoint;
            Assert.That(restored.AcknowledgedRevision, Is.Zero);
            Assert.That(restored.PendingUpload.OperationId, Is.EqualTo(upload.OperationId));
            Assert.That(restored.PendingUpload.CopyEnvelope(), Is.EqualTo(upload.CopyEnvelope()));
            Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Results).LastSequence, Is.EqualTo(7));
            await ExpectFailure<InvalidOperationException>(_context.Owner.Session.AcknowledgeUploadAsync(submission,
                upload.OperationId, Reference(upload)));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task OpenAsync_WhenSchemaOneUsesUnitySerializer_PreservesHistoryWithoutRewriting(bool acknowledged)
        {
            await _context.UsePlayerProfileAsync();
            PlayerProgressCheckpoint original = _context.Owner.Session.DurableCheckpoint;
            string profileKey = _context.Owner.Session.Profile.StorageKey;
            LegacySectionDocument[] sections = new LegacySectionDocument[original.Snapshot.Sections.Count];
            for (int index = 0; index < sections.Length; index++)
            {
                PlayerProgressSection section = original.Snapshot.Sections[index];
                sections[index] = new LegacySectionDocument
                {
                    Id = section.Id, SchemaVersion = section.SchemaVersion,
                    Payload = Convert.ToBase64String(section.CopyPayload())
                };
            }
            await _context.Owner.ShutdownAsync();
            await _context.Save.SaveAsync(profileKey, new LegacyJournalDocument
            {
                ProtocolVersion = 1, ProfileKey = profileKey, Revision = original.Revision,
                AcknowledgedRevision = acknowledged ? original.Revision : 0,
                CloudRevision = acknowledged ? "legacy-lock" : null,
                CloudSnapshotId = acknowledged ? original.Snapshot.Id : null,
                SnapshotId = original.Snapshot.Id, Sections = sections
            }, 1);
            byte[] before = _context.ReadProfileFile();
            await _context.ReopenAsync();
            PlayerProgressCheckpoint restored = _context.Owner.Session.DurableCheckpoint;
            Assert.That(_context.ReadProfileFile(), Is.EqualTo(before));
            Assert.That(restored.Snapshot.Id, Is.EqualTo(original.Snapshot.Id));
            Assert.That(restored.IsCloudBaselineUnresolved, Is.EqualTo(acknowledged));
            if (acknowledged)
            {
                Assert.That(restored.CloudRevision, Is.EqualTo("legacy-lock"));
            }
            else
            {
                Assert.That(string.IsNullOrEmpty(restored.CloudRevision), Is.True);
            }
            Assert.That(restored.CloudReference, Is.Null);
            Assert.That(restored.PendingUpload, Is.Null);
            await _context.SeedAsync(8);
            await _context.ReopenAsync();
            Assert.That(_context.Owner.Session.Read(MissionProgressDefinitions.Results).LastSequence, Is.EqualTo(8));
            Assert.That(_context.Owner.Session.DurableCheckpoint.IsCloudBaselineUnresolved, Is.EqualTo(acknowledged));
        }

        private static Task<PlayerProgressPendingUpload> PrepareAsync(PlayerProgressSession session, byte[] envelope)
        {
            return session.PrepareUploadAsync(session.DurableCheckpoint, Guid.NewGuid().ToString("N"),
                Guid.NewGuid().ToString("N"), envelope);
        }

        private static PlayerProgressCloudReference Reference(PlayerProgressPendingUpload upload)
        {
            return new PlayerProgressCloudReference(upload.ProfileKey, upload.CandidateId, upload.SnapshotId,
                upload.ContentHash, "synthetic-lock");
        }

        private static void AssertReference(PlayerProgressCloudReference actual, PlayerProgressCloudReference expected)
        {
            Assert.That(actual, Is.Not.Null);
            Assert.That(actual.ProfileKey, Is.EqualTo(expected.ProfileKey));
            Assert.That(actual.CandidateId, Is.EqualTo(expected.CandidateId));
            Assert.That(actual.SnapshotId, Is.EqualTo(expected.SnapshotId));
            Assert.That(actual.ContentHash, Is.EqualTo(expected.ContentHash));
            Assert.That(actual.WriteLock, Is.EqualTo(expected.WriteLock));
        }

        private static async Task ExpectFailure<TException>(Task task) where TException : Exception
        {
            try
            {
                await task;
            }
            catch (TException)
            {
                return;
            }
            Assert.Fail("Expected " + typeof(TException).Name);
        }

        [Serializable]
        private sealed class LegacyJournalDocument
        {
            public int ProtocolVersion;
            public string ProfileKey;
            public long Revision;
            public long AcknowledgedRevision;
            public string CloudRevision;
            public string CloudSnapshotId;
            public string SnapshotId;
            public LegacySectionDocument[] Sections;
        }

        [Serializable]
        private sealed class LegacySectionDocument
        {
            public string Id;
            public int SchemaVersion;
            public string Payload;
        }

        internal static MissionSnapshot CompletedMission()
        {
            return new MissionSnapshot(8, 8, 7f, false, true, true);
        }

        // Shared real-file test fixture, not a production data owner or serializer substitute.
        internal sealed class Context
        {
            private IApplication _application;
            private SaveConfig _config;
            private string _directory;
            private GamePlayerProgressCatalog _catalog;
            private PlayerProgressProfile _profile;

            internal GamePlayerProgressService Owner { get; private set; }
            internal DebugDataEditorRegistry Editors { get; } = new DebugDataEditorRegistry();
            internal RecordingSave Save { get; private set; }
            internal ISaveService Legacy { get; private set; }

            internal static async Task<Context> CreateAsync(bool rememberSelection = false,
                Action<GamePlayerProgressCatalog> configure = null)
            {
                Context context = new Context();
                context._config = ScriptableObject.CreateInstance<SaveConfig>();
                SerializedObject serialized = new SerializedObject(context._config);
                serialized.FindProperty("directoryName").stringValue =
                    "ProgressIntegrationTests_" + Guid.NewGuid().ToString("N");
                serialized.ApplyModifiedPropertiesWithoutUndo();
                context._directory = context._config.ResolveDirectoryPath();
                ApplicationBuilder builder = new ApplicationBuilder();
                builder.Modules.Add(new SaveModule());
                builder.Modules.Add(new UnitySaveModule(context._config));
                context._application = builder.Build();
                context.Legacy = context._application.Services.GetRequiredService<ISaveService>();
                context.Save = new RecordingSave(
                    context._application.Services.GetRequiredService<IVersionedSaveService>());
                context._catalog = new GamePlayerProgressCatalog(
                    context._application.Services.GetRequiredService<ISaveSerializer>(), 32768);
                MissionProgressDefinitions.Register(context._catalog);
                context._catalog.Register(LegacyProgressImportData.Definition, false);
                configure?.Invoke(context._catalog);
                context._profile = new PlayerProgressProfile("sandbox", "local", Guid.NewGuid().ToString("N"),
                    PlayerProgressProfileKind.Guest);
                context.Owner = new GamePlayerProgressService(context._catalog, context.Save, context.Editors);
                try
                {
                    if (rememberSelection)
                    {
                        await context.Owner.OpenStartupAsync(context._profile);
                    }
                    else
                    {
                        await context.Owner.OpenAsync(context._profile, initializeIfMissing: true);
                    }
                    context.Save.WriteCount = 0;
                    return context;
                }
                catch
                {
                    await context.DisposeAsync();
                    throw;
                }
            }

            internal async Task SeedAsync(long sequence)
            {
                PlayerProgressDraft draft = Owner.Session.BeginEdit();
                draft.Set(MissionProgressDefinitions.Results, new MissionResultData { LastSequence = sequence });
                Assert.That((await Owner.CommitAsync(Owner.Session, draft, true)).Success, Is.True);
                Save.WriteCount = 0;
            }

            internal async Task RestartAsync()
            {
                await Owner.ShutdownAsync();
                Owner = new GamePlayerProgressService(_catalog, Save, Editors);
                await Owner.OpenStartupAsync(_profile);
            }

            internal async Task ReopenAsync()
            {
                await Owner.ShutdownAsync();
                Owner = new GamePlayerProgressService(_catalog, Save, Editors);
                await Owner.OpenAsync(_profile);
            }

            internal async Task<PlayerProgressProfile> SeedOtherProfileAsync(long sequence)
            {
                PlayerProgressProfile profile = new PlayerProgressProfile(
                    "sandbox", "test-authority", Guid.NewGuid().ToString("N"), PlayerProgressProfileKind.Player);
                PlayerProgressSession session = new PlayerProgressSession(_catalog.Registry, Save, profile);
                try
                {
                    // Explicit isolated test setup, not permission to initialize a production account.
                    Assert.That((await session.OpenAsync(initializeIfMissing: true)).Success, Is.True);
                    PlayerProgressDraft draft = session.BeginEdit();
                    draft.Set(MissionProgressDefinitions.Results, new MissionResultData { LastSequence = sequence });
                    Assert.That((await session.CommitAsync(draft, true)).Success, Is.True);
                }
                finally
                {
                    await session.CloseAsync();
                }
                Save.WriteCount = 0;
                return profile;
            }

            internal async Task UsePlayerProfileAsync()
            {
                PlayerProgressProfile profile = await SeedOtherProfileAsync(1);
                await Owner.ShutdownAsync();
                _profile = profile;
                Owner = new GamePlayerProgressService(_catalog, Save, Editors);
                await Owner.OpenAsync(_profile);
            }

            internal byte[] ReadProfileFile()
            {
                return File.ReadAllBytes(Path.Combine(_directory, _profile.StorageKey + SaveConfig.FileExtension));
            }

            internal async Task DisposeAsync()
            {
                Save.FailWrites = false;
                if (Owner != null)
                {
                    await Owner.ShutdownAsync();
                }
                _application?.Dispose();
                if (_config != null)
                {
                    UnityEngine.Object.DestroyImmediate(_config);
                }
                if (Directory.Exists(_directory))
                {
                    Assert.That(Path.GetFileName(_directory), Does.StartWith("ProgressIntegrationTests_"));
                    Directory.Delete(_directory, true);
                }
            }
        }

        internal sealed class RecordingSave : IVersionedSaveService
        {
            private readonly IVersionedSaveService _inner;

            internal RecordingSave(IVersionedSaveService inner)
            {
                _inner = inner;
            }

            private TaskCompletionSource<bool> _writeGate;
            internal TaskCompletionSource<bool> WriteStarted { get; private set; }

            internal void HoldNextWrite()
            {
                WriteStarted = new TaskCompletionSource<bool>();
                _writeGate = new TaskCompletionSource<bool>();
            }

            internal async Task WaitForWriteAsync(Task competing)
            {
                Task first = await Task.WhenAny(WriteStarted.Task, competing, Task.Delay(TimeSpan.FromSeconds(5)));
                Assert.That(first, Is.SameAs(WriteStarted.Task),
                    "The competing commit must reach storage before repository contention starts.");
            }

            internal void ReleaseWrite() => _writeGate?.TrySetResult(true);

            internal bool FailWrites { get; set; }
            internal string FailKeySuffix { get; set; }
            internal int WriteCount { get; set; }

            public async Task SaveAsync<TValue>(string key, TValue value, int schemaVersion,
                CancellationToken cancellationToken = default)
            {
                if (FailWrites || FailKeySuffix != null && key.EndsWith(FailKeySuffix, StringComparison.Ordinal))
                {
                    throw new IOException("Expected local storage failure.");
                }
                TaskCompletionSource<bool> gate = _writeGate;
                if (gate != null && !gate.Task.IsCompleted)
                {
                    WriteStarted.TrySetResult(true);
                    await gate.Task;
                }
                await _inner.SaveAsync(key, value, schemaVersion, cancellationToken);
                WriteCount++;
            }

            public Task<VersionedSaveLoadResult<TValue>> TryLoadAsync<TValue>(string key, int targetSchemaVersion,
                CancellationToken cancellationToken = default)
            {
                return _inner.TryLoadAsync<TValue>(key, targetSchemaVersion, cancellationToken);
            }
        }
    }
}
