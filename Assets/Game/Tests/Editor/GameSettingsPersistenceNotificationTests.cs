using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using Cysharp.Threading.Tasks;
using Game.Debugging;
using Game.Settings;
using NUnit.Framework;
using UnityEditor;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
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

                InvalidOperationException exception = await AsyncAssert.ThrowsAsync<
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
                await AsyncAssert.ThrowsAsync<ArgumentException>(async () =>
                    await editor.WriteAsync(baseline, invalid, false, CancellationToken.None).ConfigureAwait(false));
                Assert.That(settings.MasterVolume, Is.EqualTo(1f));
                Assert.That(save.SaveCount, Is.Zero);
                save.SaveException = new InvalidOperationException("Storage unavailable");
                DebugDataApplyResult result = await editor.WriteAsync(
                    baseline, baseline.WithValue("MasterVolume", "0.25"), true, CancellationToken.None);
                Assert.That(result.RuntimeApplied, Is.True);
                Assert.That(result.Persisted, Is.Null);
                Assert.That(settings.MasterVolume, Is.EqualTo(0.25f));
                Assert.That(owner.IsDirty, Is.True);
                await AsyncAssert.ThrowsAsync<InvalidOperationException>(async () =>
                    await editor.WriteAsync(baseline, baseline, false, CancellationToken.None).ConfigureAwait(false));
                save.SaveException = null;
                await owner.SaveNowAsync();
                Assert.That(save.SaveCount, Is.EqualTo(1));
                await owner.ShutdownAsync();
                Assert.That(registry.Find("settings"), Is.Null);
                await AsyncAssert.ThrowsAsync<InvalidOperationException>(async () =>
                    await editor.ReadAsync(CancellationToken.None).ConfigureAwait(false));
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
                await AsyncAssert.ThrowsAsync<InvalidOperationException>(async () =>
                    await owner.WriteDebugDataAsync(baseline, candidate, true, CancellationToken.None).ConfigureAwait(false));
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

        [Test]
        public void Config_WhenDefaultCustomOrZero_CapturesSupportedWindows()
        {
            Assert.That(new GameSettingsPersistenceConfig().SaveDebounce, Is.EqualTo(TimeSpan.FromMilliseconds(500)));
            Assert.That(new GameSettingsPersistenceConfig(0.125).SaveDebounce,
                Is.EqualTo(TimeSpan.FromMilliseconds(125)));
            Assert.That(new GameSettingsPersistenceConfig(0).SaveDebounce, Is.EqualTo(TimeSpan.Zero));
        }

        [TestCase(-1d)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(double.NegativeInfinity)]
        [TestCase(double.MaxValue)]
        public void Config_WhenInvalid_RejectsConstructionAndSerializedCorruption(double seconds)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new GameSettingsPersistenceConfig(seconds));
            GameSettingsPersistenceConfig config = new GameSettingsPersistenceConfig();
            typeof(GameSettingsPersistenceConfig).GetField("saveDebounceSeconds",
                BindingFlags.Instance | BindingFlags.NonPublic).SetValue(config, seconds);
            Assert.Throws<ArgumentOutOfRangeException>(config.Validate);
            GameSettings settings = CreateSettings();
            StubVersionedSaveService save = new StubVersionedSaveService();
            Assert.Throws<ArgumentOutOfRangeException>(() => new GameSettingsPersistence(
                settings, save, new RecordingLogService(), config: config));
            Assert.That(save.SaveCount, Is.Zero);
        }

        [TestCase(0d)]
        [TestCase(0.02d)]
        public async Task Debounce_WhenMultipleChanges_WritesLatestSnapshotAfterScheduledTurn(double seconds)
        {
            GameSettings settings = CreateSettings();
            StubVersionedSaveService save = new StubVersionedSaveService();
            GameSettingsPersistenceConfig config = new GameSettingsPersistenceConfig(seconds);
            GameSettingsPersistence owner = new GameSettingsPersistence(
                settings, save, new RecordingLogService(), config: config);
            try
            {
                await owner.InitializeAsync();
                await owner.LoadAsync("settings");
                JsonUtility.FromJsonOverwrite("{\"saveDebounceSeconds\":30}", config);
                settings.SetMasterVolume(0.2f);
                settings.SetMusicVolume(0.3f);
                settings.SetMasterVolume(0.4f);
                Assert.That(save.SaveCount, Is.Zero, "Even zero delay must not perform inline storage I/O.");
                await WaitUntil(() => !WorkerRunning(owner));
                Assert.That(save.SaveCount, Is.EqualTo(1));
                Assert.That(save.LastData.MasterVolume, Is.EqualTo(0.4f));
                Assert.That(save.LastData.MusicVolume, Is.EqualTo(0.3f));
                Assert.That(owner.IsDirty, Is.False);
            }
            finally
            {
                owner.Dispose();
                await WaitUntil(() => !WorkerRunning(owner));
            }
        }

        [Test]
        public async Task Debounce_WhenLongWindow_RemainsDirtyUntilExplicitSave()
        {
            GameSettings settings = CreateSettings();
            StubVersionedSaveService save = new StubVersionedSaveService();
            GameSettingsPersistence owner = new GameSettingsPersistence(
                settings, save, new RecordingLogService(), config: new GameSettingsPersistenceConfig(30));
            try
            {
                await owner.InitializeAsync();
                await owner.LoadAsync("settings");
                settings.SetMasterVolume(0.4f);
                // Exceed the former fixed 500-ms window to detect accidental use of that default.
                await Task.Delay(650);
                Assert.That(save.SaveCount, Is.Zero);
                Assert.That(owner.IsDirty, Is.True);
                await owner.SaveNowAsync();
                Assert.That(save.SaveCount, Is.EqualTo(1));
                Assert.That(owner.IsDirty, Is.False);
            }
            finally
            {
                owner.Dispose();
                await WaitUntil(() => !WorkerRunning(owner));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Flush_WhenDelayPending_BypassesWindowWithoutDuplicateWrite(bool shutdown)
        {
            GameSettings settings = CreateSettings();
            StubVersionedSaveService save = new StubVersionedSaveService();
            GameSettingsPersistence owner = new GameSettingsPersistence(
                settings, save, new RecordingLogService(), config: new GameSettingsPersistenceConfig(0.02));
            try
            {
                await owner.InitializeAsync();
                await owner.LoadAsync("settings");
                settings.SetMasterVolume(0.4f);
                Assert.That(save.SaveCount, Is.Zero);
                if (shutdown)
                {
                    await owner.ShutdownAsync();
                }
                else
                {
                    await owner.SaveNowAsync();
                }
                Assert.That(save.SaveCount, Is.EqualTo(1));
                await WaitUntil(() => !WorkerRunning(owner));
                Assert.That(save.SaveCount, Is.EqualTo(1));
            }
            finally
            {
                owner.Dispose();
                await WaitUntil(() => !WorkerRunning(owner));
            }
        }

        [Test]
        public async Task Dispose_WhenDelayPending_CancelsWithoutWritingOrRescheduling()
        {
            GameSettings settings = CreateSettings();
            StubVersionedSaveService save = new StubVersionedSaveService();
            GameSettingsPersistence owner = new GameSettingsPersistence(
                settings, save, new RecordingLogService(), config: new GameSettingsPersistenceConfig(30));
            try
            {
                await owner.InitializeAsync();
                await owner.LoadAsync("settings");
                settings.SetMasterVolume(0.4f);
                Assert.That(WorkerRunning(owner), Is.True);
            }
            finally
            {
                owner.Dispose();
                await WaitUntil(() => !WorkerRunning(owner));
            }
            settings.SetMasterVolume(0.2f);
            Assert.That(WorkerRunning(owner), Is.False);
            Assert.That(save.SaveCount, Is.Zero);
        }

        [Test]
        public async Task Debounce_WhenWriteFails_PreservesDirtyDataForExplicitRecovery()
        {
            GameSettings settings = CreateSettings();
            StubVersionedSaveService save = new StubVersionedSaveService
            {
                SaveException = new InvalidOperationException("Synthetic local storage failure.")
            };
            GameSettingsPersistence owner = new GameSettingsPersistence(
                settings, save, new RecordingLogService(), config: new GameSettingsPersistenceConfig(0));
            try
            {
                await owner.InitializeAsync();
                await owner.LoadAsync("settings");
                settings.SetMasterVolume(0.4f);
                await WaitUntil(() => !WorkerRunning(owner));
                Assert.That(save.SaveAttempts, Is.EqualTo(1));
                Assert.That(save.SaveCount, Is.Zero);
                Assert.That(owner.IsDirty, Is.True);
                Assert.That(owner.LastError, Does.Contain("Synthetic local storage failure"));
                save.SaveException = null;
                await owner.SaveNowAsync();
                Assert.That(save.SaveCount, Is.EqualTo(1));
                Assert.That(save.LastData.MasterVolume, Is.EqualTo(0.4f));
                Assert.That(owner.IsDirty, Is.False);
            }
            finally
            {
                owner.Dispose();
                await WaitUntil(() => !WorkerRunning(owner));
            }
        }

        [Test]
        public async Task Debounce_WhenDataReadOnly_DoesNotScheduleOrOverwrite()
        {
            GameSettings settings = CreateSettings();
            StubVersionedSaveService save = new StubVersionedSaveService
            {
                LoadStatus = VersionedSaveLoadStatus.NewerSchema
            };
            GameSettingsPersistence owner = new GameSettingsPersistence(
                settings, save, new RecordingLogService(), config: new GameSettingsPersistenceConfig(0));
            try
            {
                await owner.InitializeAsync();
                await owner.LoadAsync("settings");
                settings.SetMasterVolume(0.4f);
                Assert.That(WorkerRunning(owner), Is.False);
                Assert.Throws<InvalidOperationException>(() => owner.SaveNowAsync());
                await owner.ShutdownAsync();
                Assert.That(save.SaveAttempts, Is.Zero);
            }
            finally
            {
                owner.Dispose();
            }
        }

        [Test]
        public async Task Installer_WhenConfigured_CapturesPolicyAndPreservesSharedServiceIdentity()
        {
            Game.PlayerProgress.Tests.GamePlayerCloudProgressTests.Fixture fixture =
                await Game.PlayerProgress.Tests.GamePlayerCloudProgressTests.Fixture.CreateAsync();
            GameObject host = new GameObject("Settings persistence composition test");
            try
            {
                CreateSettings();
                SettingsServiceInstaller installer = host.AddComponent<SettingsServiceInstaller>();
                typeof(SettingsServiceInstaller).GetField("settingsDefaults",
                    BindingFlags.Instance | BindingFlags.NonPublic).SetValue(installer, _defaults);
                JsonUtility.FromJsonOverwrite("{\"persistence\":{\"saveDebounceSeconds\":0.125}}", installer);
                ApplicationBuilder builder = new ApplicationBuilder();
                builder.Services.AddSingleton<GamePlayerProgressService>(fixture.Context.Owner);
                builder.Services.AddSingleton<IVersionedSaveService>(fixture.Context.Save);
                builder.Services.AddSingleton<ILogService>(new RecordingLogService());
                ((IModule)installer).ConfigureServices(builder.Services);
                JsonUtility.FromJsonOverwrite("{\"persistence\":{\"saveDebounceSeconds\":30}}", installer);
                using (IApplication application = builder.Build())
                {
                    GameSettingsPersistence owner = application.Services.GetRequiredService<GameSettingsPersistence>();
                    Assert.That(application.Services.GetRequiredService<IGameSettingsPersistence>(), Is.SameAs(owner));
                    Assert.That(typeof(GameSettingsPersistence).GetField("_saveDebounce",
                        BindingFlags.Instance | BindingFlags.NonPublic).GetValue(owner),
                        Is.EqualTo(TimeSpan.FromMilliseconds(125)));
                    await owner.ShutdownAsync();
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
                await fixture.DisposeAsync();
            }
        }

        [Test]
        public async Task Shutdown_WhenSaveIsAdmitted_ClosesAdmissionAndDrainsBeforeCompleting()
        {
            GameSettings settings = CreateSettings();
            StubVersionedSaveService save = new StubVersionedSaveService { SaveGate = new TaskCompletionSource<bool>() };
            GameSettingsPersistence owner = new GameSettingsPersistence(settings, save, new RecordingLogService(),
                config: new GameSettingsPersistenceConfig(30));
            try
            {
                await owner.InitializeAsync();
                await owner.LoadAsync("settings");
                settings.SetMasterVolume(0.4f);
                Task writing = owner.SaveNowAsync();
                Task first = owner.ShutdownAsync().AsTask();
                Task second = owner.ShutdownAsync().AsTask();
                try
                {
                    Assert.That(first.IsCompleted, Is.False);
                    Assert.That(second.IsCompleted, Is.False);
                    Assert.Throws<InvalidOperationException>(() => owner.SaveNowAsync());
                    await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => owner.FlushAsync());
                }
                finally
                {
                    save.SaveGate.TrySetResult(true);
                    await writing;
                    await Task.WhenAll(first, second);
                }

                Assert.That(save.SaveCount, Is.EqualTo(1));
                Assert.That(owner.IsDirty, Is.False);
                Assert.That(WorkerRunning(owner), Is.False);
            }
            finally
            {
                save.SaveGate.TrySetResult(true);
                owner.Dispose();
            }
        }

        [Test]
        public async Task Shutdown_WhenFinalWriteFails_PreservesDirtyStateForShutdownRetry()
        {
            GameSettings settings = CreateSettings();
            StubVersionedSaveService save = new StubVersionedSaveService();
            GameSettingsPersistence owner = new GameSettingsPersistence(settings, save, new RecordingLogService(),
                config: new GameSettingsPersistenceConfig(30));
            try
            {
                await owner.InitializeAsync();
                await owner.LoadAsync("settings");
                settings.SetMasterVolume(0.6f);
                save.SaveException = new InvalidOperationException("write failed");
                await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => owner.ShutdownAsync().AsTask());
                Assert.That(owner.IsDirty, Is.True);
                Assert.That(save.SaveCount, Is.Zero);
                save.SaveException = null;
                await owner.ShutdownAsync();
                Assert.That(save.SaveCount, Is.EqualTo(1));
                Assert.That(owner.IsDirty, Is.False);
            }
            finally
            {
                owner.Dispose();
            }
        }

        [Test]
        public async Task Dispose_WhenRegistered_RevokesEditorWithoutFlushingDirtySettings()
        {
            GameSettings settings = CreateSettings();
            StubVersionedSaveService save = new StubVersionedSaveService();
            DebugDataEditorRegistry registry = new DebugDataEditorRegistry();
            GameSettingsPersistence owner = new GameSettingsPersistence(settings, save, new RecordingLogService(), registry,
                config: new GameSettingsPersistenceConfig(30));
            try
            {
                await owner.InitializeAsync();
                await owner.LoadAsync("settings");
                IDebugDataEditor lease = registry.Find("settings");
                Assert.That(lease, Is.Not.Null);
                settings.SetMasterVolume(0.4f);
                owner.Dispose();
                await owner.ShutdownAsync();
                Assert.That(registry.Find("settings"), Is.Null);
                Assert.That(save.SaveCount, Is.Zero);
                Assert.That(WorkerRunning(owner), Is.False);
                await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => lease.ReadAsync(CancellationToken.None));
            }
            finally
            {
                owner.Dispose();
            }
        }

        private static bool WorkerRunning(GameSettingsPersistence owner) => (bool)typeof(GameSettingsPersistence)
            .GetField("_debounceWorkerRunning", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(owner);

        private static async Task WaitUntil(Func<bool> ready)
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(5);
            while (!ready() && DateTime.UtcNow < deadline)
            {
                await Task.Delay(5);
            }
            Assert.That(ready(), Is.True, "The scheduled local settings operation did not settle before the deadline.");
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
            public TaskCompletionSource<bool> SaveGate { get; set; }

            public int SaveCount { get; private set; }
            public int SaveAttempts { get; private set; }
            public GameSettingsData LastData { get; private set; }

            public async Task SaveAsync<TValue>(
                string key,
                TValue value,
                int schemaVersion,
                CancellationToken cancellationToken = default)
            {
                SaveAttempts++;
                if (SaveException != null)
                {
                    throw SaveException;
                }
                if (SaveGate != null)
                {
                    await SaveGate.Task;
                }
                SaveCount++;
                LastData = value as GameSettingsData;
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
