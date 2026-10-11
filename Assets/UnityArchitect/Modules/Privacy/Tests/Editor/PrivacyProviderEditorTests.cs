using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Privacy.AppOwned;
using UnityArchitect.Platforms.Unity.Privacy.Editor;

namespace UnityArchitect.Platforms.Unity.Privacy.Tests
{
    public sealed class PrivacyProviderEditorTests
    {
        private AppOwnedPrivacyConsentProviderFactoryAsset _provider;
        private PrivacyConsentCatalog _catalog;
        private PrivacyConfiguration _configuration;
        private PrivacyProviderEditor _editor;

        [SetUp]
        public void SetUp()
        {
            _provider = ScriptableObject.CreateInstance<AppOwnedPrivacyConsentProviderFactoryAsset>();
            _catalog = ScriptableObject.CreateInstance<PrivacyConsentCatalog>();
            _configuration = ScriptableObject.CreateInstance<PrivacyConfiguration>();
            SetPurposes("analytics", "ads");
            SerializedObject owner = new SerializedObject(_configuration);
            owner.FindProperty("catalog").objectReferenceValue = _catalog;
            owner.ApplyModifiedPropertiesWithoutUndo();
            _editor = (PrivacyProviderEditor)UnityEditor.Editor.CreateEditor(_provider);
            _editor.Configuration = _configuration;
            typeof(PrivacyProviderEditor).GetField("_catalog", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(_editor, _catalog);
        }

        [TearDown]
        public void TearDown()
        {
            Undo.ClearUndo(_provider);
            Object.DestroyImmediate(_editor);
            Object.DestroyImmediate(_configuration);
            Object.DestroyImmediate(_catalog);
            Object.DestroyImmediate(_provider);
        }

        [Test]
        public void Selection_WhenValid_UsesProviderInspectorAndSupportsUndo()
        {
            Assert.That(Select(Snapshot()), Is.True);
            Assert.That(_provider.PurposeIds[0], Is.EqualTo("ads"));
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            Assert.That(_provider.PurposeIds[0], Is.EqualTo("analytics"));
        }

        [Test]
        public void Selection_WhenInspectorWasDestroyed_PreservesPurpose()
        {
            EditorUiSelectionSnapshot snapshot = Snapshot();
            Object.DestroyImmediate(_editor);
            Assert.That(Select(snapshot), Is.False);
            Assert.That(_provider.PurposeIds[0], Is.EqualTo("analytics"));
        }

        [TestCase("duplicate")]
        [TestCase("deleted")]
        [TestCase("context")]
        public void Selection_WhenContextChanges_PreservesPurpose(string change)
        {
            EditorUiSelectionSnapshot snapshot = Snapshot();
            if (change == "context")
            {
                _editor.Configuration = null;
            }
            else
            {
                SetPurposes(change == "duplicate" ? new[] { "ads", "ads" } : new[] { "analytics" });
            }

            Assert.That(Select(snapshot), Is.False);
            Assert.That(_provider.PurposeIds[0], Is.EqualTo("analytics"));
        }

        private EditorUiSelectionSnapshot Snapshot()
        {
            return new EditorUiSelectionSnapshot(_provider, _catalog, _configuration);
        }

        private bool Select(EditorUiSelectionSnapshot snapshot)
        {
            return _editor.SelectPurpose("purposeId", "ads", _catalog, _configuration, snapshot);
        }

        private void SetPurposes(params string[] ids)
        {
            SerializedObject owner = new SerializedObject(_catalog);
            SerializedProperty purposes = owner.FindProperty("purposes");
            purposes.arraySize = ids.Length;
            for (int index = 0; index < ids.Length; index++)
            {
                purposes.GetArrayElementAtIndex(index).FindPropertyRelative("id").stringValue = ids[index];
            }

            owner.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
