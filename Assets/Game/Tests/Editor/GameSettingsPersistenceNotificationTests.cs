using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using Game.Debugging;
using Game.Settings;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Save;

namespace Game.Tests
{
    public sealed class GameSettingsPersistenceNotificationTests
    {
        private GameSettingsDefaults _defaults;

        [TearDown]
        public void TearDown()
        {
            if (_defaults != null)
            {
                UnityEngine.Object.DestroyImmediate(_defaults);
                _defaults = null;
            }
        }

        [Test]
        public async Task Changed_WhenStateMutates_IsolatedAndObservable()
        {
            GameSettings settings = CreateSettings();
            StubVersionedSaveService saveService =
                new StubVersionedSaveService();
            RecordingLogService logging = new RecordingLogService();
            GameSettingsPersistence persistence =
                new GameSettingsPersistence(
                    settings,
                    saveService,
                    logging);
            int notifications = 0;
            persistence.Changed += () => notifications++;
            persistence.Changed += () =>
                throw new InvalidOperationException("consumer failed");

            await persistence.InitializeAsync();
            VersionedSaveLoadStatus status =
                await persistence.LoadAsync("settings");

            Assert.That(status, Is.EqualTo(VersionedSaveLoadStatus.NotFound));
            Assert.That(notifications, Is.EqualTo(1));
            Assert.That(logging.WarningCount, Is.EqualTo(1));

            settings.SetMasterVolume(0.25f);

            Assert.That(persistence.IsDirty, Is.True);
            Assert.That(notifications, Is.EqualTo(2));

            await persistence.SaveNowAsync();

            Assert.That(saveService.SaveCount, Is.EqualTo(1));
            Assert.That(persistence.IsDirty, Is.False);
            Assert.That(persistence.LastSavedAtUtc, Is.Not.Null);
            Assert.That(notifications, Is.EqualTo(4));
            Assert.That(logging.WarningCount, Is.EqualTo(4));

            await persistence.ShutdownAsync();
            persistence.Dispose();
        }

        [Test]
        public async Task LoadAsync_WhenSaveIsNewer_NotifiesReadOnlyState()
        {
            GameSettingsPersistence persistence =
                new GameSettingsPersistence(
                    CreateSettings(),
                    new StubVersionedSaveService
                    {
                        LoadStatus = VersionedSaveLoadStatus.NewerSchema
                    },
                    new RecordingLogService());
            int notifications = 0;
            persistence.Changed += () => notifications++;

            try
            {
                await persistence.InitializeAsync();
                VersionedSaveLoadStatus status =
                    await persistence.LoadAsync("settings");

                Assert.That(
                    status,
                    Is.EqualTo(VersionedSaveLoadStatus.NewerSchema));
                Assert.That(
                    persistence.State,
                    Is.EqualTo(
                        GameSettingsPersistenceState.ReadOnlyNewerSchema));
                Assert.That(persistence.CanWrite, Is.False);
                Assert.That(notifications, Is.EqualTo(1));
            }
            finally
            {
                await persistence.ShutdownAsync();
                persistence.Dispose();
            }
        }

        [Test]
        public async Task LoadAsync_WhenProviderFails_NotifiesFailedState()
        {
            GameSettingsPersistence persistence =
                new GameSettingsPersistence(
                    CreateSettings(),
                    new StubVersionedSaveService
                    {
                        LoadException =
                            new InvalidOperationException("load failed")
                    },
                    new RecordingLogService());
            int notifications = 0;
            persistence.Changed += () => notifications++;

            try
            {
                await persistence.InitializeAsync();

                InvalidOperationException exception = Assert.ThrowsAsync<
                    InvalidOperationException>(
                    async () => await persistence.LoadAsync("settings"));

                Assert.That(exception.Message, Is.EqualTo("load failed"));
                Assert.That(
                    persistence.State,
                    Is.EqualTo(GameSettingsPersistenceState.Failed));
                Assert.That(persistence.LastError, Does.Contain("load failed"));
                Assert.That(notifications, Is.EqualTo(1));
            }
            finally
            {
                await persistence.ShutdownAsync();
                persistence.Dispose();
            }
        }

        [Test]
        public async Task DebugApply_WhenInvalidOrSaveFails_PreservesTruthfulRuntimeOutcome()
        {
            GameSettings settings = CreateSettings();
            StubVersionedSaveService save = new StubVersionedSaveService();
            DebugDataEditorRegistry registry = new DebugDataEditorRegistry();
            GameSettingsPersistence owner = new GameSettingsPersistence(
                settings, save, new RecordingLogService(), registry);
            try
            {
                await owner.InitializeAsync();
                Assert.That(registry.Find("settings"), Is.Null);
                await owner.LoadAsync("settings");
                IDebugDataEditor editor = registry.Find("settings");
                Assert.That(editor, Is.Not.Null);
                DebugDataSnapshot baseline = await editor.ReadAsync(CancellationToken.None);
                DebugDataSnapshot invalid = baseline.WithValue("MasterVolume", "0.25")
                    .WithValue("LanguageCode", "invalid language!");
                Assert.ThrowsAsync<ArgumentException>(async () =>
                    await editor.WriteAsync(baseline, invalid, false, CancellationToken.None));
                Assert.That(settings.MasterVolume, Is.EqualTo(1f));
                Assert.That(save.SaveCount, Is.Zero);
                save.SaveException = new InvalidOperationException("Storage unavailable");
                DebugDataApplyResult result = await editor.WriteAsync(
                    baseline, baseline.WithValue("MasterVolume", "0.25"), true, CancellationToken.None);
                Assert.That(result.RuntimeApplied, Is.True);
                Assert.That(result.Persisted, Is.Null);
                Assert.That(settings.MasterVolume, Is.EqualTo(0.25f));
                Assert.That(owner.IsDirty, Is.True);
                Assert.ThrowsAsync<InvalidOperationException>(async () =>
                    await editor.WriteAsync(baseline, baseline, false, CancellationToken.None));
                save.SaveException = null;
                await owner.SaveNowAsync();
                Assert.That(save.SaveCount, Is.EqualTo(1));
                await owner.ShutdownAsync();
                Assert.That(registry.Find("settings"), Is.Null);
                Assert.ThrowsAsync<InvalidOperationException>(async () =>
                    await editor.ReadAsync(CancellationToken.None));
            }
            finally
            {
                owner.Dispose();
            }
        }

        [Test]
        public async Task DebugApply_WhenStorageReadOnly_AllowsRuntimeButRejectsSave()
        {
            GameSettings settings = CreateSettings();
            StubVersionedSaveService save = new StubVersionedSaveService
            {
                LoadStatus = VersionedSaveLoadStatus.NewerSchema
            };
            GameSettingsPersistence owner = new GameSettingsPersistence(settings, save, new RecordingLogService());
            try
            {
                await owner.InitializeAsync();
                await owner.LoadAsync("settings");
                Assert.That(owner.DebugCapabilities, Is.EqualTo(DebugDataCapabilities.Apply));
                DebugDataSnapshot baseline = await owner.ReadDebugDataAsync(CancellationToken.None);
                GameSettingsData candidate = settings.CreateData();
                candidate.MasterVolume = 0.5f;
                Assert.ThrowsAsync<InvalidOperationException>(async () =>
                    await owner.WriteDebugDataAsync(baseline, candidate, true, CancellationToken.None));
                Assert.That(settings.MasterVolume, Is.EqualTo(1f));
                DebugDataApplyResult result = await owner.WriteDebugDataAsync(
                    baseline, candidate, false, CancellationToken.None);
                Assert.That(result.RuntimeApplied, Is.True);
                Assert.That(result.PersistenceRequested, Is.False);
                Assert.That(save.SaveCount, Is.Zero);
                await owner.ShutdownAsync();
            }
            finally
            {
                owner.Dispose();
            }
        }

        private GameSettings CreateSettings()
        {
            _defaults = ScriptableObject.CreateInstance<GameSettingsDefaults>();
            SerializedObject serialized = new SerializedObject(_defaults);
            serialized.FindProperty("masterVolume").floatValue = 1f;
            serialized.FindProperty("musicVolume").floatValue = 1f;
            serialized.FindProperty("soundVolume").floatValue = 1f;
            serialized.FindProperty("vibrationEnabled").boolValue = true;
            serialized.FindProperty("qualityPresetId").stringValue = "medium";
            serialized.FindProperty("languageCode").stringValue = "en";
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return new GameSettings(_defaults);
        }

        private sealed class StubVersionedSaveService :
            IVersionedSaveService
        {
            public VersionedSaveLoadStatus LoadStatus { get; set; } =
                VersionedSaveLoadStatus.NotFound;

            public Exception LoadException { get; set; }
            public Exception SaveException { get; set; }

            public int SaveCount { get; private set; }

            public Task SaveAsync<TValue>(
                string key,
                TValue value,
                int schemaVersion,
                CancellationToken cancellationToken = default)
            {
                if (SaveException != null)
                {
                    return Task.FromException(SaveException);
                }
                SaveCount++;
                return Task.CompletedTask;
            }

            public Task<VersionedSaveLoadResult<TValue>> TryLoadAsync<TValue>(
                string key,
                int targetSchemaVersion,
                CancellationToken cancellationToken = default)
            {
                if (LoadException != null)
                {
                    return Task.FromException<
                        VersionedSaveLoadResult<TValue>>(LoadException);
                }

                VersionedSaveLoadResult<TValue> result =
                    (VersionedSaveLoadResult<TValue>)Activator.CreateInstance(
                        typeof(VersionedSaveLoadResult<TValue>),
                        BindingFlags.Instance | BindingFlags.NonPublic,
                        null,
                        new object[]
                        {
                            LoadStatus,
                            default(TValue),
                            targetSchemaVersion,
                            targetSchemaVersion,
                            string.Empty
                        },
                        null);
                return Task.FromResult(result);
            }
        }

        private sealed class RecordingLogService : ILogService
        {
            public int WarningCount { get; private set; }

            public ILogService ForSource(string source) => this;
            public bool IsEnabled(LogLevel level) => true;

            public void Log(LogLevel level, string message)
            {
                if (level == LogLevel.Warning)
                {
                    WarningCount++;
                }
            }

            public void Log(
                LogLevel level,
                string message,
                Exception exception)
            {
                Log(level, message);
            }
        }
    }
}
