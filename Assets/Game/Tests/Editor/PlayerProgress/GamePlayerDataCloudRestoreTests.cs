using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game.Gameplay;
using Game.Debugging;
using Game.Persistent;
using Game.Settings;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Save;
using Fixture = Game.PlayerProgress.Tests.GamePlayerCloudProgressTests.Fixture;

namespace Game.PlayerProgress.Tests
{
    public sealed class GamePlayerDataCloudRestoreTests
    {
        private static readonly PlayerProgressDataDefinition<InventoryData> Inventory =
            new PlayerProgressDataDefinition<InventoryData>("test.inventory", 1,
                () => new InventoryData(), value => value.Gems < 0 ? "Invalid gems." : null);
        private static readonly PlayerProgressDataDefinition<ChapterData> Chapter =
            new PlayerProgressDataDefinition<ChapterData>("test.chapter", 1,
                () => new ChapterData(), value => value.Completed < 0 ? "Invalid chapter." : null);
        private Fixture _fixture;
        private GameSettingsDefaults _defaults;
        private GameSettings _settings;
        private GameSettingsProgressSynchronizer _synchronizer;

        [SetUp]
        public async Task SetUp()
        {
            _defaults = ScriptableObject.CreateInstance<GameSettingsDefaults>();
            SerializedObject serialized = new SerializedObject(_defaults);
            serialized.FindProperty("languageCode").stringValue = "en";
            serialized.ApplyModifiedPropertiesWithoutUndo();
            await CreateAsync();
        }

        [TearDown]
        public async Task TearDown()
        {
            _synchronizer?.Dispose();
            if (_fixture != null)
            {
                await _fixture.DisposeAsync();
            }
            UnityEngine.Object.DestroyImmediate(_defaults);
        }

        [Test]
        public async Task Cloud_WhenAllLocalFilesDeleted_RestoresWholeGameAndTwoNewDataTypes()
        {
            await _fixture.LoadAsync();
            SetPreferences();
            PlayerProgressSession session = _fixture.Context.Owner.Session;
            PlayerProgressDraft draft = session.BeginEdit();
            draft.Set(MissionProgressDefinitions.Results, new MissionResultData { LastSequence = 12 });
            draft.Set(MissionProgressDefinitions.Rewards,
                new MissionRewardData { CoinBalance = 250, LastClaimedSequence = 12 });
            draft.Set(Inventory, new InventoryData { Gems = 73 });
            draft.Set(Chapter, new ChapterData { Completed = 8 });
            Assert.That((await _fixture.Context.Owner.CommitAsync(session, draft, false)).Success, Is.True);
            await _fixture.Service.SaveAsync();
            Assert.That(_fixture.Remote.Writes, Is.EqualTo(1));
            PlayerProgressCloudReadResult remote = _fixture.Remote.Result;
            _synchronizer.Dispose();
            await _fixture.DisposeAsync();
            _fixture = null;
            // Dispose deletes the test's real save directory. The next installation has no local files.
            await CreateAsync();
            _fixture.Remote.Result = remote;
            Assert.That(_settings.LanguageCode, Is.EqualTo("en"));
            await _fixture.LoadAsync();
            AssertPreferences();
            session = _fixture.Context.Owner.Session;
            Assert.That(session.Read(MissionProgressDefinitions.Results).LastSequence, Is.EqualTo(12));
            Assert.That(session.Read(MissionProgressDefinitions.Rewards).CoinBalance, Is.EqualTo(250));
            Assert.That(session.Read(Inventory).Gems, Is.EqualTo(73));
            Assert.That(session.Read(Chapter).Completed, Is.EqualTo(8));
            Assert.That(_fixture.Routes.Restarts, Is.EqualTo(1));
            Assert.That(_fixture.Remote.Writes, Is.Zero);
        }

        [Test]
        public async Task Save_WhenOnlyPreferencesChanged_CapturesWithoutWaitingForDebounce()
        {
            await _fixture.LoadAsync();
            SetPreferences();
            await _fixture.Service.SaveAsync();
            Assert.That(_fixture.Remote.Writes, Is.EqualTo(1));
            _settings.SetLanguageCode("ja");
            await _fixture.Service.RequestLoadAsync();
            await _fixture.Service.ConfirmLoadAsync(_fixture.Routes);
            AssertPreferences();
        }

        [Test]
        public async Task Defer_WhenRemoteHasDifferentSettings_DoesNotApplyOrOverwrite()
        {
            await _fixture.LoadAsync();
            SetPreferences();
            await _fixture.Service.SaveAsync();
            _settings.SetLanguageCode("ja");
            await _fixture.Service.RequestLoadAsync();
            await _fixture.Service.DeferAsync();
            await _fixture.Service.SaveAsync();
            Assert.That(_settings.LanguageCode, Is.EqualTo("ja"));
            Assert.That(_fixture.Remote.Writes, Is.EqualTo(1));
        }

        [Test]
        public async Task Save_WhenLocalWriteFails_DoesNotUploadPartialGameData()
        {
            await _fixture.LoadAsync();
            SetPreferences();
            _fixture.Context.Save.FailWrites = true;
            await _fixture.Service.SaveAsync();
            Assert.That(_fixture.Remote.Writes, Is.Zero);
            AssertPreferences();
            _fixture.Context.Save.FailWrites = false;
        }

        [Test]
        public async Task Restore_WhenOldSnapshotHasNoSettings_DoesNotBorrowPreviousAccountSettings()
        {
            SetPreferences();
            _fixture.CloudSnapshot = WithoutSettings(_fixture.CloudSnapshot);
            _fixture.Remote.Result = _fixture.CandidateResult();
            await _fixture.LoadAsync();
            Assert.That(_settings.LanguageCode, Is.EqualTo("en"));
            Assert.That(_settings.MasterVolume, Is.EqualTo(_defaults.MasterVolume));
            Assert.That(_fixture.Remote.Writes, Is.Zero);
        }

        [Test]
        public async Task Restore_WhenRouteFailsAfterReplacement_RetryKeepsRestoredPreferences()
        {
            await _fixture.LoadAsync();
            SetPreferences();
            await _fixture.Service.SaveAsync();
            _settings.SetLanguageCode("ja");
            await _fixture.Service.RequestLoadAsync();
            _fixture.Routes.FailAfterReplace = true;
            await _fixture.Service.ConfirmLoadAsync(_fixture.Routes);
            AssertPreferences();
            await _fixture.Service.RetryRecoveryAsync();
            AssertPreferences();
            Assert.That(_fixture.Service.Capture().CanSave, Is.True);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Load_WhenLegacySettingsExist_MigratesOnceAndSavesOnlyTheGameCheckpoint(
            bool existingPlayerProfile)
        {
            _synchronizer.Dispose();
            if (existingPlayerProfile)
            {
                await _fixture.Context.UsePlayerProfileAsync();
            }
            PlayerProgressSession oldSession = _fixture.Context.Owner.Session;
            PlayerProgressDraft legacyDraft = oldSession.BeginEdit();
            legacyDraft.ReplaceWith(WithoutSettings(oldSession.DurableCheckpoint.Snapshot));
            Assert.That((await oldSession.CommitAsync(legacyDraft, true)).Success, Is.True);
            await _fixture.Context.ReopenAsync();
            SetPreferences();
            await _fixture.Context.Save.SaveAsync("settings", _settings.CreateData(),
                GameSettingsSaveSchema.CurrentVersion);
            _settings.ApplyDefaults();
            _synchronizer = new GameSettingsProgressSynchronizer(_settings, _fixture.Context.Owner);
            using (GameSettingsPersistence persistence = new GameSettingsPersistence(
                _settings, _fixture.Context.Save, new TestLog(), profile: _synchronizer))
            {
                await persistence.InitializeAsync();
                Assert.That(await persistence.LoadAsync("settings"), Is.EqualTo(VersionedSaveLoadStatus.Succeeded));
                AssertPreferences();
                _settings.SetLanguageCode("ja");
                await persistence.SaveNowAsync();
                Assert.That(_fixture.Context.Owner.Session.Read(GameSettingsProgressDefinition.Definition)
                    .Value.LanguageCode, Is.EqualTo("ja"));
                VersionedSaveLoadResult<GameSettingsData> legacy =
                    await _fixture.Context.Save.TryLoadAsync<GameSettingsData>("settings",
                        GameSettingsSaveSchema.CurrentVersion);
                Assert.That(legacy.Value.LanguageCode, Is.EqualTo("vi"), "Legacy file is import-only.");
                await persistence.ShutdownAsync();
            }
        }

        [Test]
        public async Task BlockedSettingsCapture_DoesNotBlockOtherProgressSaves()
        {
            SetPreferences();
            await _synchronizer.SaveAsync(default);
            _synchronizer.BlockCapture("incompatible schema");
            _settings.SetLanguageCode("ja");

            PlayerProgressCommitResult result = await _fixture.Context.Owner.SaveAsync(default);

            Assert.That(result.Success, Is.True);
            Assert.That(_fixture.Context.Owner.Session.Read(GameSettingsProgressDefinition.Definition)
                .Value.LanguageCode, Is.EqualTo("vi"));
            Assert.CatchAsync<InvalidOperationException>(() => _synchronizer.SaveAsync(default));
        }

        [Test]
        public async Task SettingsDraft_WhenProfileChangesWithSameValues_RejectsOldContext()
        {
            using (GameSettingsPersistence persistence = new GameSettingsPersistence(
                _settings, _fixture.Context.Save, new TestLog(), profile: _synchronizer))
            {
                await persistence.InitializeAsync();
                await persistence.LoadAsync("settings");
                DebugDataSnapshot baseline = await persistence.ReadDebugDataAsync(default);
                await _fixture.LoadAsync();
                GameSettingsData changed = _settings.CreateData();
                changed.LanguageCode = "vi";
                try
                {
                    await persistence.WriteDebugDataAsync(baseline, changed, false, default);
                    Assert.Fail("A previous profile's draft must not apply to the new profile.");
                }
                catch (InvalidOperationException)
                {
                    Assert.That(_settings.LanguageCode, Is.EqualTo("en"));
                }
                await persistence.ShutdownAsync();
            }
        }

        private static PlayerProgressSnapshot WithoutSettings(PlayerProgressSnapshot source)
        {
            List<PlayerProgressSection> sections = new List<PlayerProgressSection>();
            foreach (PlayerProgressSection section in source.Sections)
            {
                if (section.Id != GameSettingsProgressDefinition.Definition.Id)
                {
                    sections.Add(section);
                }
            }
            return new PlayerProgressSnapshot(Guid.NewGuid().ToString("N"), sections);
        }

        private sealed class TestLog : ILogService
        {
            public ILogService ForSource(string source) => this;
            public bool IsEnabled(LogLevel level) => false;
            public void Log(LogLevel level, string message) { }
            public void Log(LogLevel level, string message, Exception exception) { }
        }

        private async Task CreateAsync()
        {
            _fixture = await Fixture.CreateAsync(catalog =>
            {
                catalog.Register(GameSettingsProgressDefinition.Definition, false);
                catalog.Register(Inventory);
                catalog.Register(Chapter);
            });
            _settings = new GameSettings(_defaults);
            _synchronizer = new GameSettingsProgressSynchronizer(_settings, _fixture.Context.Owner);
            _synchronizer.Activate();
        }

        private void SetPreferences()
        {
            _settings.SetMasterVolume(0.21f);
            _settings.SetMusicVolume(0.32f);
            _settings.SetSoundVolume(0.43f);
            _settings.SetVibrationEnabled(true);
            _settings.SetQualityPresetId("high");
            _settings.SetLanguageCode("vi");
        }

        private void AssertPreferences()
        {
            Assert.That(_settings.MasterVolume, Is.EqualTo(0.21f));
            Assert.That(_settings.MusicVolume, Is.EqualTo(0.32f));
            Assert.That(_settings.SoundVolume, Is.EqualTo(0.43f));
            Assert.That(_settings.VibrationEnabled, Is.True);
            Assert.That(_settings.QualityPresetId, Is.EqualTo("high"));
            Assert.That(_settings.LanguageCode, Is.EqualTo("vi"));
        }

        [Serializable]
        private sealed class InventoryData
        {
            public int Gems;
        }

        [Serializable]
        private sealed class ChapterData
        {
            public int Completed;
        }
    }
}
