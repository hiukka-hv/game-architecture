using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Game.Debugging;
using Game.Gameplay;
using Game.Persistent;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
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

            internal static async Task<Context> CreateAsync()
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
                context._profile = new PlayerProgressProfile("sandbox", "local", Guid.NewGuid().ToString("N"),
                    PlayerProgressProfileKind.Guest);
                context.Owner = new GamePlayerProgressService(context._catalog, context.Save, context.Editors);
                try
                {
                    await context.Owner.OpenAsync(context._profile, initializeIfMissing: true);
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

            internal bool FailWrites { get; set; }
            internal int WriteCount { get; set; }

            public async Task SaveAsync<TValue>(string key, TValue value, int schemaVersion,
                CancellationToken cancellationToken = default)
            {
                if (FailWrites)
                {
                    throw new IOException("Expected local storage failure.");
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
