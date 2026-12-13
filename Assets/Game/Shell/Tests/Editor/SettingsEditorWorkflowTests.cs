using System;
using System.Reflection;
using Game.Editor;
using Game.Settings;
using Game.Splash;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Localization;

namespace Game.Tests
{
    public sealed class SettingsEditorWorkflowTests
    {
        private GameSettingsDefaults _defaults;
        private LocalizationConfig _localization;
        private SettingsEditorUtility.SelectionSnapshot _snapshot;

        [SetUp]
        public void SetUp()
        {
            _defaults = ScriptableObject.CreateInstance<GameSettingsDefaults>();
            _localization = ScriptableObject.CreateInstance<LocalizationConfig>();
            JsonUtility.FromJsonOverwrite(
                "{\"defaultLocale\":\"en\",\"fallbackLocale\":\"en\"," +
                "\"tables\":[{\"locale\":\"en\",\"entries\":[]}]}", _localization);
            _snapshot = new SettingsEditorUtility.SelectionSnapshot();
            SelectSnapshot(_localization);
            _snapshot.Refresh();
        }

        [TearDown]
        public void TearDown()
        {
            _snapshot.Dispose();
            UnityEngine.Object.DestroyImmediate(_defaults);
            UnityEngine.Object.DestroyImmediate(_localization);
        }

        [Test]
        public void Snapshot_WhenDefaultsIdIsMissing_StillOffersValidLocale()
        {
            Assert.That(_snapshot.Locales, Does.Contain("en"));
            Assert.That(_defaults.LanguageCode, Is.Null.Or.Empty);
        }

        [Test]
        public void Snapshot_WhenReadRepeatedly_ReusesOptionsUntilRefresh()
        {
            string[] before = _snapshot.Locales;
            for (int index = 0; index < 100; index++)
            {
                Assert.That(_snapshot.Locales, Is.SameAs(before));
            }
            _snapshot.Invalidate();
            Assert.That(_snapshot.Locales, Is.SameAs(before));
            _snapshot.Refresh();
            Assert.That(_snapshot.Locales, Is.Not.SameAs(before));
        }

        [Test]
        public void Snapshot_WhenOwnerChanges_RemovesOldChoicesWhilePending()
        {
            SelectSnapshot(null);
            Assert.That(_snapshot.Locales, Does.Not.Contain("en"));
            _snapshot.Refresh();
            Assert.That(_snapshot.LocaleError, Does.Contain("Assign"));
        }

        [Test]
        public void Snapshot_WhenCatalogBecomesInvalid_ReportsErrorAndRemovesChoices()
        {
            JsonUtility.FromJsonOverwrite(
                "{\"tables\":[{\"locale\":\"en\"},{\"locale\":\"en\"}]}", _localization);
            _snapshot.Invalidate();
            _snapshot.Refresh();
            Assert.That(_snapshot.LocaleError, Does.Contain("duplicate"));
            Assert.That(_snapshot.Locales, Has.Length.EqualTo(1));
        }

        [Test]
        public void ApplySelection_WhenStoredIdIsInvalid_RepairsWithUndo()
        {
            using SerializedObject serialized = new SerializedObject(_defaults);
            SerializedProperty language = serialized.FindProperty("languageCode");
            language.stringValue = "missing";
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Undo.IncrementCurrentGroup();
            SettingsEditorUtility.ApplySelection(language, "en",
                value => SettingsEditorUtility.ValidateLanguage(value, _localization));
            serialized.ApplyModifiedProperties();
            Undo.FlushUndoRecordObjects();
            Assert.That(_defaults.LanguageCode, Is.EqualTo("en"));
            Undo.PerformUndo();
            Assert.That(_defaults.LanguageCode, Is.EqualTo("missing"));
            Undo.PerformRedo();
            Assert.That(_defaults.LanguageCode, Is.EqualTo("en"));
        }

        [Test]
        public void ApplySelection_WhenChoiceWasRemoved_RejectsWithoutChangingStoredId()
        {
            using SerializedObject serialized = new SerializedObject(_defaults);
            SerializedProperty language = serialized.FindProperty("languageCode");
            language.stringValue = "missing";
            serialized.ApplyModifiedPropertiesWithoutUndo();
            JsonUtility.FromJsonOverwrite("{\"tables\":[]}", _localization);
            Assert.Throws<InvalidOperationException>(() =>
                SettingsEditorUtility.ApplySelection(language, "en",
                    value => SettingsEditorUtility.ValidateLanguage(value, _localization)));
            serialized.ApplyModifiedProperties();
            Assert.That(_defaults.LanguageCode, Is.EqualTo("missing"));
        }

        [Test]
        public void ApplyData_WhenPresetVolumesAreOutOfRange_NormalizesBeforeMutation()
        {
            GameSettingsData data = new GameSettingsData
            {
                MasterVolume = 2f,
                MusicVolume = -1f,
                SoundVolume = 0.25f,
                VibrationEnabled = true,
                LanguageCode = "en",
                QualityPresetId = "medium"
            };

            SettingsEditorUtility.ApplyData(
                _defaults,
                data,
                "Test normalize settings preset");

            Assert.That(_defaults.MasterVolume, Is.EqualTo(1f));
            Assert.That(_defaults.MusicVolume, Is.EqualTo(0f));
            Assert.That(_defaults.SoundVolume, Is.EqualTo(0.25f));
            Assert.That(_defaults.LanguageCode, Is.EqualTo("en"));
            Assert.That(_defaults.QualityPresetId, Is.EqualTo("medium"));
        }

        [Test]
        public void Snapshot_WhenDisposed_DoesNotRefreshOrNotify()
        {
            int notifications = 0;
            _snapshot.Changed += () => notifications++;
            _snapshot.Invalidate();
            _snapshot.Dispose();
            _snapshot.Refresh();
            Assert.That(notifications, Is.Zero);
        }

        [Test]
        public void FindUniqueAsset_WhenMatchesAreAmbiguous_ReturnsNoOwner()
        {
            string token = "SettingsOwner" + Guid.NewGuid().ToString("N");
            string first = "Assets/" + token + "First.asset";
            string second = "Assets/" + token + "Second.asset";
            try
            {
                string filter = "t:SplashConfig " + token;
                Assert.That(SettingsEditorUtility.FindUniqueAsset<SplashConfig>(filter), Is.Null);
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<SplashConfig>(), first);
                SplashConfig unique = SettingsEditorUtility.FindUniqueAsset<SplashConfig>(filter);
                Assert.That(unique, Is.Not.Null);
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<SplashConfig>(), second);
                Assert.That(SettingsEditorUtility.FindUniqueAsset<SplashConfig>(filter), Is.Null);
            }
            finally
            {
                AssetDatabase.DeleteAsset(first);
                AssetDatabase.DeleteAsset(second);
            }
        }

        [Test]
        public void SettingsWindowSelection_WhenSerialized_RetainsExplicitAsset()
        {
            const string field = "defaults";
            EditorWindow window = ScriptableObject.CreateInstance<SettingsManagerWindow>();
            UnityEngine.Object selected = _defaults;
            try
            {
                using SerializedObject serialized = new SerializedObject(window);
                SerializedProperty selection = serialized.FindProperty(field);
                selection.objectReferenceValue = selected;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                string json = JsonUtility.ToJson(window);
                selection.objectReferenceValue = null;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                JsonUtility.FromJsonOverwrite(json, window);
                serialized.Update();
                Assert.That(serialized.FindProperty(field).objectReferenceValue, Is.SameAs(selected));
                Assert.That(serialized.FindProperty("selectionInitialized").boolValue, Is.True);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(window);
            }
        }

        [Test]
        public void Snapshot_WhenQualityOwnerIsInvalid_DoesNotOfferAmbiguousPresets()
        {
            Type qualityType = typeof(SettingsEditorUtility.SelectionSnapshot).GetMethod(
                "Select", BindingFlags.Instance | BindingFlags.NonPublic).GetParameters()[2].ParameterType;
            ScriptableObject quality = ScriptableObject.CreateInstance(qualityType);
            try
            {
                typeof(SettingsEditorUtility.SelectionSnapshot).GetMethod(
                    "Select", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(
                    _snapshot, new object[] { _defaults, _localization, quality });
                _snapshot.Refresh();
                Assert.That(_snapshot.Presets, Does.Contain("medium"));
                JsonUtility.FromJsonOverwrite("{\"presets\":[]}", quality);
                _snapshot.Invalidate();
                _snapshot.Refresh();
                Assert.That(_snapshot.Presets, Has.Length.EqualTo(1));
                Assert.That(_snapshot.QualityError, Is.Not.Null.And.Not.Empty);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(quality);
            }
        }

        private void SelectSnapshot(LocalizationConfig localization)
        {
            // Quality is optional in these locale cases; this test assembly does not reference its adapter.
            typeof(SettingsEditorUtility.SelectionSnapshot).GetMethod(
                "Select", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(
                _snapshot, new object[] { _defaults, localization, null });
        }
    }
}
