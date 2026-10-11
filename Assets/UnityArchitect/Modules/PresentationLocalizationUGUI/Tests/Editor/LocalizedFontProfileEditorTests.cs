using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Localization.Editor.Tests
{
    public sealed class LocalizedFontProfileEditorTests
    {
        private LocalizationConfig _previous;
        private LocalizationConfig _config;
        private LocalizedFontProfile _profile;

        [SetUp]
        public void SetUp()
        {
            _previous = LocalizationConfigEditorUtility.GetActiveConfig();
            _config = ScriptableObject.CreateInstance<LocalizationConfig>();
            _profile = ScriptableObject.CreateInstance<LocalizedFontProfile>();
            SetLocales("en", "vi");
            SerializedObject owner = new SerializedObject(_profile);
            owner.FindProperty("localeFonts").arraySize = 1;
            owner.ApplyModifiedPropertiesWithoutUndo();
            SetActiveConfig(_config);
        }

        [TearDown]
        public void TearDown()
        {
            SetActiveConfig(_previous);
            if (_profile != null)
            {
                Undo.ClearUndo(_profile);
                UnityEngine.Object.DestroyImmediate(_profile);
            }
            UnityEngine.Object.DestroyImmediate(_config);
        }

        [Test]
        public void ApplyLocale_WhenCurrent_UsesCatalogIdAndSupportsUndo()
        {
            Assert.That(Select("vi"), Is.True);
            Assert.That(ReadLocale(), Is.EqualTo("vi"));
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            Assert.That(ReadLocale(), Is.Empty);
        }

        [TestCase("unknown")]
        [TestCase("")]
        public void ApplyLocale_WhenChoiceMissing_PreservesStoredId(string choice)
        {
            WriteLocale("legacy");
            Assert.That(Select(choice), Is.False);
            Assert.That(ReadLocale(), Is.EqualTo("legacy"));
        }

        [Test]
        public void ApplyLocale_WhenSourceHasDuplicateIds_RejectsAmbiguousChoice()
        {
            SetLocales("en", "EN");
            Assert.That(LocalizedFontProfileEditor.ReadLocaleCounts(_config)["en"], Is.EqualTo(2));
            Assert.That(Select("en"), Is.False);
            Assert.That(ReadLocale(), Is.Empty);
        }

        [TestCase("config")]
        [TestCase("owner")]
        [TestCase("selection")]
        [TestCase("reorder")]
        [TestCase("destroy")]
        public void ApplyLocale_WhenSnapshotChanges_RejectsOldMenu(string change)
        {
            EditorUiSelectionSnapshot ownerSnapshot = new EditorUiSelectionSnapshot(_profile);
            EditorUiSelectionSnapshot configSnapshot = new EditorUiSelectionSnapshot(_config);
            if (change == "config")
            {
                SetLocales("en", "fr");
            }
            else if (change == "owner")
            {
                WriteLocale("legacy");
            }
            else if (change == "selection")
            {
                SetActiveConfig(null);
            }
            else if (change == "reorder")
            {
                SerializedObject owner = new SerializedObject(_profile);
                owner.FindProperty("localeFonts").InsertArrayElementAtIndex(0);
                owner.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(_profile);
            }

            Assert.That(LocalizedFontProfileEditor.ApplyLocale(_profile, 0, "vi", _config,
                ownerSnapshot, configSnapshot), Is.False);
        }

        [Test]
        public void ApplyLocale_WhenLocaleAlreadyAssignedToAnotherRow_RejectsDuplicateMapping()
        {
            SerializedObject owner = new SerializedObject(_profile);
            SerializedProperty rows = owner.FindProperty("localeFonts");
            rows.arraySize = 2;
            rows.GetArrayElementAtIndex(1).FindPropertyRelative("locale").stringValue = "vi";
            owner.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(Select("vi"), Is.False);
            Assert.That(ReadLocale(), Is.Empty);
        }

        [Test]
        public void ReadLocaleCounts_WhenNoConfig_ReturnsNoInventedChoices()
        {
            Assert.That(LocalizedFontProfileEditor.ReadLocaleCounts(null), Is.Empty);
        }

        private bool Select(string locale) => LocalizedFontProfileEditor.ApplyLocale(
            _profile, 0, locale, _config, new EditorUiSelectionSnapshot(_profile),
            new EditorUiSelectionSnapshot(_config));

        private string ReadLocale() => new SerializedObject(_profile).FindProperty("localeFonts")
            .GetArrayElementAtIndex(0).FindPropertyRelative("locale").stringValue;

        private void WriteLocale(string locale)
        {
            SerializedObject owner = new SerializedObject(_profile);
            owner.FindProperty("localeFonts").GetArrayElementAtIndex(0)
                .FindPropertyRelative("locale").stringValue = locale;
            owner.ApplyModifiedPropertiesWithoutUndo();
        }

        private void SetLocales(params string[] locales)
        {
            SerializedObject owner = new SerializedObject(_config);
            SerializedProperty tables = owner.FindProperty("tables");
            tables.arraySize = locales.Length;
            for (int index = 0; index < locales.Length; index++)
            {
                tables.GetArrayElementAtIndex(index).FindPropertyRelative("locale").stringValue = locales[index];
            }

            owner.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetActiveConfig(LocalizationConfig config)
        {
            typeof(LocalizationConfigEditorUtility).GetField("_activeConfig",
                BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, config);
            typeof(LocalizationConfigEditorUtility).GetField("_activeConfigResolved",
                BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, true);
        }
    }
}
