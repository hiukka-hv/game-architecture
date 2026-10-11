using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Quality;
using UnityArchitect.Platforms.Unity.Quality.Editor;

namespace UnityArchitect.Platforms.Unity.Quality.Tests
{
    public sealed class QualityConfigEditorTests
    {
        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic;
        private QualityConfig _config;
        private QualityConfigEditor _editor;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<QualityConfig>();
            _editor = (QualityConfigEditor)UnityEditor.Editor.CreateEditor(_config);
            Invoke("UpdateQualityNames", new object[] { new[] { "Low", "Medium", "High" } });
            Synchronize();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_editor);
            Undo.ClearUndo(_config);
            UnityEngine.Object.DestroyImmediate(_config);
        }

        [Test]
        public void Snapshot_WhenUnchanged_ReusesChoicesWithoutWritingCaseVariants()
        {
            SetValue("defaultPresetId", " MEDIUM ");
            SetValue("presets.Array.data[1].qualityLevelName", "medium");
            Synchronize();
            object first = Field("_defaultChoices");
            object levels = Field("_levelChoices");
            for (int index = 0; index < 10; index++)
            {
                Synchronize();
                Assert.That(Field("_defaultChoices"), Is.SameAs(first));
                Assert.That(Field("_levelChoices"), Is.SameAs(levels));
            }

            Assert.That(Apply("defaultPresetId", first, 1, new[] { "low", "medium", "high" }), Is.False);
            Assert.That(_config.DefaultPresetId, Is.EqualTo(" MEDIUM "));
            Assert.That(_config.Presets[1].QualityLevelName, Is.EqualTo("medium"));
        }

        [TestCase("deleted", "Missing: deleted")]
        [TestCase("", "None")]
        public void Snapshot_WhenIdentityMissing_PreservesItUntilExplicitChoice(string stored, string label)
        {
            SetValue("defaultPresetId", stored);
            Synchronize();
            object snapshot = Field("_defaultChoices");
            Assert.That(((string[])Member(snapshot, "Labels"))[0], Is.EqualTo(label));
            Assert.That(_config.DefaultPresetId, Is.EqualTo(stored));
            Assert.That(Apply("defaultPresetId", snapshot, 2, new[] { "low", "medium", "high" }), Is.True);
            _editor.serializedObject.ApplyModifiedProperties();
            Assert.That(_config.DefaultPresetId, Is.EqualTo("medium"));
        }

        [Test]
        public void Snapshot_WhenNormalizedIdsDuplicate_ExcludesAmbiguousChoices()
        {
            SetValue("presets.Array.data[0].id", " MEDIUM ");
            Synchronize();
            object snapshot = Field("_defaultChoices");
            Assert.That(((string[])Member(snapshot, "Labels"))[0], Is.EqualTo("Ambiguous: medium"));
            Assert.That((string[])Member(snapshot, "Values"), Is.EqualTo(new[] { "high" }));
            Assert.That(_config.DefaultPresetId, Is.EqualTo("medium"));
        }

        [Test]
        public void QualityNames_WhenRenamedDuplicatedOrEmpty_RefreshesWithoutRepairingStoredValue()
        {
            Invoke("UpdateQualityNames", new object[] { new[] { "Medium", " medium ", "Renamed" } });
            Synchronize();
            object row = ((Array)Field("_levelChoices")).GetValue(1);
            Assert.That(((string[])Member(row, "Labels"))[0], Is.EqualTo("Ambiguous: Medium"));
            Assert.That((string[])Member(row, "Values"), Is.EqualTo(new[] { "Renamed" }));
            Invoke("UpdateQualityNames", new object[] { Array.Empty<string>() });
            Synchronize();
            row = ((Array)Field("_levelChoices")).GetValue(1);
            Assert.That((string[])Member(row, "Values"), Is.Empty);
            Assert.That(_config.Presets[1].QualityLevelName, Is.EqualTo("Medium"));
        }

        [Test]
        public void Selection_WhenSourceOrPropertyChanged_RejectsStaleChoice()
        {
            object snapshot = Field("_defaultChoices");
            Assert.That(Apply("defaultPresetId", snapshot, 2, new[] { "low", "medium" }), Is.False);
            Assert.That(Apply("defaultPresetId", snapshot, 2, new[] { "high", "HIGH" }), Is.False);
            SetValue("defaultPresetId", "low");
            Assert.That(Apply("defaultPresetId", snapshot, 2, new[] { "low", "medium", "high" }), Is.False);
            Assert.That(_config.DefaultPresetId, Is.EqualTo("low"));
        }

        [Test]
        public void Selection_WhenApplied_CanUndoAndRefreshSelectedIdentity()
        {
            Undo.IncrementCurrentGroup();
            Assert.That(Apply("defaultPresetId", Field("_defaultChoices"), 2,
                new[] { "low", "medium", "high" }), Is.True);
            _editor.serializedObject.ApplyModifiedProperties();
            Undo.FlushUndoRecordObjects();
            Synchronize();
            Assert.That(_config.DefaultPresetId, Is.EqualTo("high"));
            Undo.PerformUndo();
            Synchronize();
            Assert.That(_config.DefaultPresetId, Is.EqualTo("medium"));
            Assert.That((int)Member(Field("_defaultChoices"), "SelectedIndex"), Is.EqualTo(1));
        }

        [Test]
        public void Snapshot_WhenInvalidatedOrReenabled_RebuildsAndStopsDisabledPolling()
        {
            object before = Field("_defaultChoices");
            Invoke("InvalidateSnapshot");
            Synchronize();
            Assert.That(Field("_defaultChoices"), Is.Not.SameAs(before));
            Invoke("OnDisable");
            Invoke("OnDisable");
            Invoke("PollQualityNames");
            Assert.That(Field("_defaultChoices"), Is.Null);
            Invoke("OnEnable");
            Synchronize();
            Assert.That(Field("_defaultChoices"), Is.Not.Null);
        }

        [Test]
        public void Validation_WhenConfigChanges_DiscardsPreviousSuccess()
        {
            Invoke("ValidateConfig");
            Assert.That(Field("_validationMessage"), Is.Not.Null);
            SetValue("defaultPresetId", "missing");
            Synchronize();
            Assert.That(Field("_validationMessage"), Is.Null);
        }

        private void Synchronize()
        {
            _editor.serializedObject.Update();
            Invoke("EnsureSnapshots");
        }

        private void SetValue(string path, string value)
        {
            _editor.serializedObject.Update();
            _editor.serializedObject.FindProperty(path).stringValue = value;
            _editor.serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }

        private bool Apply(string path, object snapshot, int index, string[] source)
        {
            return (bool)typeof(QualityConfigEditor).GetMethod("ApplyChoice",
                BindingFlags.Static | BindingFlags.NonPublic).Invoke(null,
                new object[] { _editor.serializedObject.FindProperty(path), snapshot, index, source });
        }

        private object Field(string name)
        {
            return typeof(QualityConfigEditor).GetField(name, InstanceFlags).GetValue(_editor);
        }

        private static object Member(object owner, string name)
        {
            return owner.GetType().GetField(name).GetValue(owner);
        }

        private void Invoke(string name, params object[] args)
        {
            typeof(QualityConfigEditor).GetMethod(name, InstanceFlags).Invoke(_editor, args);
        }
    }
}
