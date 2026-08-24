using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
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

            public int SaveCount { get; private set; }

            public Task SaveAsync<TValue>(
                string key,
                TValue value,
                int schemaVersion,
                CancellationToken cancellationToken = default)
            {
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
