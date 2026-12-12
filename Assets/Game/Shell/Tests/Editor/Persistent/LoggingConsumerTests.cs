using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Game.Settings;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Save;

namespace Game.Persistent.Tests
{
    [TestFixture]
    public sealed class LoggingConsumerTests
    {
        private GameSettingsDefaults _defaults;
        private GameSettings _settings;

        [SetUp]
        public void SetUp()
        {
            _defaults =
                ScriptableObject.CreateInstance<GameSettingsDefaults>();

            SerializedObject serialized =
                new SerializedObject(_defaults);
            serialized.FindProperty("qualityPresetId").stringValue =
                "medium";
            serialized.FindProperty("languageCode").stringValue =
                "en";
            serialized.ApplyModifiedPropertiesWithoutUndo();

            _settings = new GameSettings(_defaults);
        }

        [TearDown]
        public void TearDown()
        {
            if (_defaults != null)
            {
                UnityEngine.Object.DestroyImmediate(_defaults);
            }
        }

        [Test]
        public async Task InitializeAsync_WhenLocaleIsMissing_LogsScopedWarning()
        {
            RecordingLogService logging = new RecordingLogService();
            StubLocalizationService localization =
                new StubLocalizationService("fr");
            LocalizationSettingsSynchronizer synchronizer =
                new LocalizationSettingsSynchronizer(
                    _settings,
                    localization,
                    logging);

            await synchronizer.InitializeAsync();

            Assert.That(logging.Source, Is.EqualTo("Localization"));
            Assert.That(logging.LastLevel, Is.EqualTo(LogLevel.Warning));
            Assert.That(
                logging.LastMessage,
                Does.Contain("falling back to 'fr'"));
            Assert.That(_settings.LanguageCode, Is.EqualTo("fr"));
            Assert.That(localization.CurrentLocale, Is.EqualTo("fr"));
        }

        [TestCase(
            VersionedSaveLoadStatus.Corrupted,
            GameSettingsPersistenceState.Ready)]
        [TestCase(
            VersionedSaveLoadStatus.NewerSchema,
            GameSettingsPersistenceState.ReadOnlyNewerSchema)]
        [TestCase(
            VersionedSaveLoadStatus.MigrationMissing,
            GameSettingsPersistenceState.ReadOnlyMigrationMissing)]
        public async Task LoadAsync_WhenLoadNeedsAttention_LogsScopedWarning(
            VersionedSaveLoadStatus status,
            GameSettingsPersistenceState expectedState)
        {
            RecordingLogService logging = new RecordingLogService();
            GameSettingsPersistence persistence =
                new GameSettingsPersistence(
                    _settings,
                    new StubVersionedSaveService(status),
                    logging);

            try
            {
                VersionedSaveLoadStatus result =
                    await persistence.LoadAsync("settings_game");

                Assert.That(result, Is.EqualTo(status));
                Assert.That(persistence.State, Is.EqualTo(expectedState));
                Assert.That(logging.Source, Is.EqualTo("Settings"));
                Assert.That(logging.LastLevel, Is.EqualTo(LogLevel.Warning));
                Assert.That(logging.LastMessage, Is.Not.Empty);
            }
            finally
            {
                persistence.Dispose();
            }
        }

        private sealed class RecordingLogService :
            ILogService
        {
            public string Source { get; private set; }

            public LogLevel? LastLevel { get; private set; }

            public string LastMessage { get; private set; }

            public ILogService ForSource(string source)
            {
                Source = source;
                return this;
            }

            public bool IsEnabled(LogLevel level)
            {
                return true;
            }

            public void Log(
                LogLevel level,
                string message)
            {
                LastLevel = level;
                LastMessage = message;
            }

            public void Log(
                LogLevel level,
                string message,
                Exception exception)
            {
                LastLevel = level;
                LastMessage = message;
            }
        }

        private sealed class StubLocalizationService :
            ILocalizationService
        {
            private readonly IReadOnlyList<string> _availableLocales;

            public string CurrentLocale { get; private set; }

            public string FallbackLocale { get; }

            public IReadOnlyList<string> AvailableLocales =>
                _availableLocales;

            public event Action<string> LocaleChanged
            {
                add { }
                remove { }
            }

            public StubLocalizationService(string fallbackLocale)
            {
                FallbackLocale = fallbackLocale;
                CurrentLocale = fallbackLocale;
                _availableLocales = new[] { fallbackLocale };
            }

            public void SetLocale(string locale)
            {
                CurrentLocale = locale;
            }

            public bool TryGet(
                string key,
                out string value)
            {
                value = null;
                return false;
            }

            public string Get(
                string key,
                string fallback = null)
            {
                return fallback;
            }

            public string Format(
                string key,
                params object[] arguments)
            {
                return key;
            }
        }

        private sealed class StubVersionedSaveService :
            IVersionedSaveService
        {
            private readonly VersionedSaveLoadStatus _status;

            public StubVersionedSaveService(
                VersionedSaveLoadStatus status)
            {
                _status = status;
            }

            public Task SaveAsync<TValue>(
                string key,
                TValue value,
                int schemaVersion,
                CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }

            public Task<VersionedSaveLoadResult<TValue>> TryLoadAsync<TValue>(
                string key,
                int targetSchemaVersion,
                CancellationToken cancellationToken = default)
            {
                VersionedSaveLoadResult<TValue> result =
                    (VersionedSaveLoadResult<TValue>)Activator.CreateInstance(
                        typeof(VersionedSaveLoadResult<TValue>),
                        BindingFlags.Instance | BindingFlags.NonPublic,
                        null,
                        new object[]
                        {
                            _status,
                            default(TValue),
                            targetSchemaVersion + 1,
                            targetSchemaVersion,
                            "test load warning"
                        },
                        null);

                return Task.FromResult(result);
            }
        }
    }
}
