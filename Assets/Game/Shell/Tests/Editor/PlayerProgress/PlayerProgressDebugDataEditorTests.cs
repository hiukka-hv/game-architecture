using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Game.Debugging;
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
    public sealed class PlayerProgressDebugDataEditorTests
    {
        private IApplication _application;
        private SaveConfig _config;
        private string _directory;
        private GamePlayerProgressService _owner;
        private GamePlayerProgressCatalog _catalog;
        private DebugDataEditorRegistry _editors;
        private PlayerProgressProfile _profile;
        private PlayerProgressDataDefinition<InventoryData> _inventory;
        private PlayerProgressDataDefinition<MapData> _map;
        private IVersionedSaveService _save;

        [SetUp]
        public async Task SetUp()
        {
            _config = ScriptableObject.CreateInstance<SaveConfig>();
            SerializedObject serialized = new SerializedObject(_config);
            serialized.FindProperty("directoryName").stringValue =
                "ProgressEditorTests_" + Guid.NewGuid().ToString("N");
            serialized.ApplyModifiedPropertiesWithoutUndo();
            _directory = _config.ResolveDirectoryPath();
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Modules.Add(new SaveModule());
            builder.Modules.Add(new UnitySaveModule(_config));
            _application = builder.Build();
            _save = _application.Services.GetRequiredService<IVersionedSaveService>();
            _catalog = new GamePlayerProgressCatalog(
                _application.Services.GetRequiredService<ISaveSerializer>(), 32768);
            _inventory = new PlayerProgressDataDefinition<InventoryData>(
                "player.inventory", 1, () => new InventoryData { Weapons = Array.Empty<int>() },
                data => data.Coins < 0 || data.Weapons == null ? "Invalid inventory." : null);
            _map = new PlayerProgressDataDefinition<MapData>(
                "player.map", 1, () => new MapData { Chapter = 0 },
                data => data.Chapter < 0 ? "Invalid map." : null);
            _catalog.Register(_inventory);
            _catalog.Register(_map);
            _catalog.Register(new PlayerProgressDataDefinition<MapData>(
                "internal.import", 1, () => new MapData(), data => null), false);
            _catalog.AddValidation(snapshot => _catalog.Registry.Read(snapshot, _map).Chapter >
                _catalog.Registry.Read(snapshot, _inventory).Coins ? "Chapter exceeds coins." : null);
            _editors = new DebugDataEditorRegistry();
            _owner = new GamePlayerProgressService(_catalog, _save, _editors);
            _profile = new PlayerProgressProfile("sandbox", "local", Guid.NewGuid().ToString("N"),
                PlayerProgressProfileKind.Guest);
            await _owner.OpenAsync(_profile, initializeIfMissing: true);
        }

        [TearDown]
        public async Task TearDown()
        {
            if (_owner != null)
            {
                await _owner.ShutdownAsync();
            }
            _application?.Dispose();
            if (_config != null)
            {
                UnityEngine.Object.DestroyImmediate(_config);
            }
            if (Directory.Exists(_directory))
            {
                Assert.That(Path.GetFileName(_directory), Does.StartWith("ProgressEditorTests_"));
                Directory.Delete(_directory, true);
            }
        }

        [Test]
        public async Task WriteAsync_WhenNewSectionsAreRegistered_AppliesAndPersistsWithoutCustomAdapters()
        {
            IDebugDataEditor inventory = _editors.Find("player.inventory");
            IDebugDataEditor map = _editors.Find("player.map");
            DebugDataSnapshot baseline = await inventory.ReadAsync(default);
            DebugDataDocument document = baseline.Document.SetValue("Coins", "75").AddItem("Weapons");
            document = document.SetValue("Weapons/0", "12");
            DebugDataApplyResult applied = await inventory.WriteAsync(
                baseline, baseline.WithDocument(document), true, default);
            Assert.That(applied.RuntimeApplied, Is.True);
            Assert.That(applied.Persisted, Is.True);
            Assert.That(_owner.Session.Read(_inventory).Weapons, Is.EqualTo(new[] { 12 }));
            baseline = await map.ReadAsync(default);
            Assert.That((await map.WriteAsync(baseline, baseline.WithValue("Chapter", "3"),
                true, default)).Persisted, Is.True);
            await _owner.ShutdownAsync();
            _owner = new GamePlayerProgressService(_catalog, _save, _editors);
            await _owner.OpenAsync(_profile);
            Assert.That(_owner.Session.Read(_inventory).Coins, Is.EqualTo(75));
            Assert.That(_owner.Session.Read(_map).Chapter, Is.EqualTo(3));
        }

        [Test]
        public async Task WriteAsync_WhenAnotherSectionChanged_RejectsTheOldDraft()
        {
            IDebugDataEditor editor = _editors.Find("player.map");
            DebugDataSnapshot baseline = await editor.ReadAsync(default);
            PlayerProgressDraft transaction = _owner.Session.BeginEdit();
            transaction.Set(_inventory, new InventoryData { Coins = 10, Weapons = Array.Empty<int>() });
            await _owner.CommitAsync(_owner.Session, transaction, true);
            try
            {
                await editor.WriteAsync(baseline, baseline.WithValue("Chapter", "1"), false, default);
                Assert.Fail("The previous profile revision must not overwrite newer data.");
            }
            catch (InvalidOperationException)
            {
                Assert.That(_owner.Session.Read(_map).Chapter, Is.Zero);
            }
        }

        [Test]
        public async Task WriteAsync_WhenCrossSectionValidationFails_DoesNotPublishOrSave()
        {
            IDebugDataEditor editor = _editors.Find("player.map");
            DebugDataSnapshot baseline = await editor.ReadAsync(default);
            long revision = _owner.Session.Revision;
            DebugDataApplyResult result = await editor.WriteAsync(baseline,
                baseline.WithValue("Chapter", "2"), true, default);
            Assert.That(result.RuntimeApplied, Is.False);
            Assert.That(result.Persisted, Is.False);
            Assert.That(result.Error, Does.Contain("Chapter exceeds coins"));
            Assert.That(_owner.Session.Revision, Is.EqualTo(revision));
            Assert.That(_owner.Session.Read(_map).Chapter, Is.Zero);
        }

        [Test]
        public async Task WriteAsync_WhenRuntimeOnly_ShutdownFlushesAndInvalidatesTheEditorLease()
        {
            IDebugDataEditor editor = _editors.Find("player.inventory");
            DebugDataSnapshot baseline = await editor.ReadAsync(default);
            await editor.WriteAsync(baseline, baseline.WithValue("Coins", "8"), false, default);
            Assert.That(_owner.Session.IsDirty, Is.True);
            await _owner.ShutdownAsync();
            Assert.That(_editors.Find("player.inventory"), Is.Null);
            try
            {
                await editor.ReadAsync(default);
                Assert.Fail("A stopped editor must not access a later profile.");
            }
            catch (InvalidOperationException)
            {
                Assert.That(editor.Capabilities, Is.EqualTo(DebugDataCapabilities.ReadOnly));
            }
            _owner = new GamePlayerProgressService(_catalog, _save, _editors);
            await _owner.OpenAsync(_profile);
            Assert.That(_owner.Session.Read(_inventory).Coins, Is.EqualTo(8));
        }

        [Test]
        public async Task WriteAsync_WhenReadOnly_RejectsMutationEvenWhenCalledDirectly()
        {
            IDebugDataEditor editor = _editors.Find("internal.import");
            DebugDataSnapshot baseline = await editor.ReadAsync(default);
            try
            {
                await editor.WriteAsync(baseline, baseline.WithValue("Chapter", "1"), true, default);
                Assert.Fail("Read-only permission must not depend on button visibility.");
            }
            catch (InvalidOperationException)
            {
                Assert.That(editor.Capabilities, Is.EqualTo(DebugDataCapabilities.ReadOnly));
            }
        }

        [Test]
        public async Task WriteAsync_WhenStorageFails_KeepsLiveDataAndReportsUnconfirmedPersistence()
        {
            await _owner.ShutdownAsync();
            FailingSave save = new FailingSave(_save);
            _owner = new GamePlayerProgressService(_catalog, save, _editors);
            await _owner.OpenAsync(_profile);
            IDebugDataEditor editor = _editors.Find("player.inventory");
            DebugDataSnapshot baseline = await editor.ReadAsync(default);
            save.FailWrites = true;
            DebugDataApplyResult failed = await editor.WriteAsync(
                baseline, baseline.WithValue("Coins", "80"), true, default);
            Assert.That(failed.RuntimeApplied, Is.False);
            Assert.That(failed.Persisted, Is.Null);
            Assert.That(_owner.Session.Read(_inventory).Coins, Is.Zero);
            save.FailWrites = false;
            Assert.That((await editor.WriteAsync(baseline, baseline.WithValue("Coins", "80"),
                true, default)).Persisted, Is.True);
        }

        [Test]
        public async Task ShutdownAsync_WhenDirtySaveFails_RefusesClosureAndCanRetry()
        {
            await _owner.ShutdownAsync();
            FailingSave save = new FailingSave(_save);
            _owner = new GamePlayerProgressService(_catalog, save, _editors);
            await _owner.OpenAsync(_profile);
            PlayerProgressDraft draft = _owner.Session.BeginEdit();
            draft.Set(_inventory, new InventoryData { Coins = 17, Weapons = Array.Empty<int>() });
            await _owner.CommitAsync(_owner.Session, draft, false);
            save.FailWrites = true;
            try
            {
                await _owner.ShutdownAsync();
                Assert.Fail("A dirty profile must not silently close after a failed save.");
            }
            catch (AggregateException failure)
            {
                Assert.That(failure.InnerExceptions, Has.Some.TypeOf<IOException>());
                Assert.That(_editors.Find("player.inventory"), Is.Null);
            }
            save.FailWrites = false;
            await _owner.ShutdownAsync();
            _owner = new GamePlayerProgressService(_catalog, _save, _editors);
            await _owner.OpenAsync(_profile);
            Assert.That(_owner.Session.Read(_inventory).Coins, Is.EqualTo(17));
        }

        [Test]
        public async Task OpenAsync_WhenMissingWithoutCreationPermission_DoesNotInventProgress()
        {
            await _owner.ShutdownAsync();
            _owner = new GamePlayerProgressService(_catalog, _save, _editors);
            PlayerProgressProfile fresh = new PlayerProgressProfile("sandbox", "local", "fresh-player",
                PlayerProgressProfileKind.Guest);
            try
            {
                await _owner.OpenAsync(fresh);
                Assert.Fail("A missing journal is not permission to create defaults.");
            }
            catch (InvalidOperationException exception)
            {
                Assert.That(exception.Message, Does.Contain("NotFound"));
                Assert.That(_editors.Find("player.inventory"), Is.Null);
            }
            await _owner.OpenAsync(fresh, initializeIfMissing: true);
            Assert.That(_owner.Session.Read(_inventory).Coins, Is.Zero);
        }

        [Test]
        public async Task OpenAsync_WhenDifferentProfileRequested_RejectsImplicitAccountSwitch()
        {
            PlayerProgressSession original = _owner.Session;
            try
            {
                await _owner.OpenAsync(new PlayerProgressProfile("sandbox", "local", "another-player",
                    PlayerProgressProfileKind.Guest));
                Assert.Fail("An open profile must not be replaced implicitly.");
            }
            catch (InvalidOperationException)
            {
                Assert.That(_owner.Session, Is.SameAs(original));
            }
        }

        [Test]
        public async Task CommitAsync_WhenObserverThrows_StillPublishesAndNotifiesOtherObservers()
        {
            int notifications = 0;
            UnityEngine.TestTools.LogAssert.Expect(
                UnityEngine.LogType.Exception,
                new System.Text.RegularExpressions.Regex("Expected observer failure"));
            _owner.Changed += () => throw new InvalidOperationException("Expected observer failure.");
            _owner.Changed += () => notifications++;
            PlayerProgressDraft transaction = _owner.Session.BeginEdit();
            transaction.Set(_inventory, new InventoryData { Coins = 9, Weapons = Array.Empty<int>() });
            Assert.That((await _owner.CommitAsync(_owner.Session, transaction, true)).Success, Is.True);
            Assert.That(notifications, Is.EqualTo(1));
            Assert.That(_owner.Session.Read(_inventory).Coins, Is.EqualTo(9));
        }

        [Serializable]
        private sealed class InventoryData
        {
            public int Coins;
            public int[] Weapons;
        }

        [Serializable]
        private sealed class MapData
        {
            public int Chapter;
        }

        private sealed class FailingSave : IVersionedSaveService
        {
            private readonly IVersionedSaveService _inner;

            public FailingSave(IVersionedSaveService inner)
            {
                _inner = inner;
            }

            public bool FailWrites { get; set; }

            public Task SaveAsync<TValue>(string key, TValue value, int schemaVersion,
                CancellationToken cancellationToken = default)
            {
                if (FailWrites)
                {
                    throw new IOException("Expected storage failure.");
                }
                return _inner.SaveAsync(key, value, schemaVersion, cancellationToken);
            }

            public Task<VersionedSaveLoadResult<TValue>> TryLoadAsync<TValue>(
                string key, int targetSchemaVersion, CancellationToken cancellationToken = default)
            {
                return _inner.TryLoadAsync<TValue>(key, targetSchemaVersion, cancellationToken);
            }
        }
    }
}
