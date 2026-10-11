using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Advertising;
using UnityArchitect.Platforms.Unity.Advertising.Editor;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Systems.Advertising.Tests
{
    public sealed class AdvertisingCatalogSelectionTests
    {
        private AdvertisingCatalog _catalog;
        private AdvertisingConfiguration _configuration;
        private AdvertisingPlacementAsset _placement;
        private AdvertisingPlacementAsset _target;

        [SetUp]
        public void SetUp()
        {
            _catalog = ScriptableObject.CreateInstance<AdvertisingCatalog>();
            _configuration = ScriptableObject.CreateInstance<AdvertisingConfiguration>();
            _placement = ScriptableObject.CreateInstance<AdvertisingPlacementAsset>();
            _target = ScriptableObject.CreateInstance<AdvertisingPlacementAsset>();
            SetString(_placement, "placementKey", "rewarded");
            SetString(_placement, "formatKey", "rewarded");
            SetString(_target, "placementKey", "old");
            SerializedObject catalog = new SerializedObject(_catalog);
            SerializedProperty placements = catalog.FindProperty("placements");
            placements.arraySize = 1;
            placements.GetArrayElementAtIndex(0).objectReferenceValue = _placement;
            catalog.ApplyModifiedPropertiesWithoutUndo();
            SerializedObject owner = new SerializedObject(_configuration);
            owner.FindProperty("catalog").objectReferenceValue = _catalog;
            owner.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            Undo.ClearUndo(_target);
            Object.DestroyImmediate(_configuration);
            Object.DestroyImmediate(_catalog);
            Object.DestroyImmediate(_target);
            Object.DestroyImmediate(_placement);
        }

        [Test]
        public void Selection_WhenValid_SupportsUndo()
        {
            Assert.That(Select(new EditorUiSelectionSnapshot(_target), Context()), Is.True);
            Assert.That(_target.PlacementKey, Is.EqualTo("rewarded"));
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            Assert.That(_target.PlacementKey, Is.EqualTo("old"));
        }

        [TestCase("renamed")]
        [TestCase("removed")]
        [TestCase("duplicate")]
        [TestCase("owner")]
        public void Selection_WhenSourceChanges_PreservesTarget(string change)
        {
            EditorUiSelectionSnapshot targets = new EditorUiSelectionSnapshot(_target);
            EditorUiSelectionSnapshot context = Context();
            if (change == "renamed")
            {
                SetString(_placement, "placementKey", "renamed");
            }
            else if (change == "owner")
            {
                SerializedObject owner = new SerializedObject(_configuration);
                owner.FindProperty("catalog").objectReferenceValue = null;
                owner.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                SerializedObject owner = new SerializedObject(_catalog);
                SerializedProperty placements = owner.FindProperty("placements");
                placements.arraySize = change == "removed" ? 0 : 2;
                owner.ApplyModifiedPropertiesWithoutUndo();
            }

            Assert.That(Select(targets, context), Is.False);
            Assert.That(_target.PlacementKey, Is.EqualTo("old"));
        }

        private EditorUiSelectionSnapshot Context()
        {
            return new EditorUiSelectionSnapshot(_configuration, _catalog);
        }

        private bool Select(EditorUiSelectionSnapshot targets, EditorUiSelectionSnapshot context)
        {
            MethodInfo apply = typeof(AdvertisingPlacementIdPropertyDrawer).GetMethod(
                "ApplySelection", BindingFlags.Static | BindingFlags.NonPublic);
            return (bool)apply.Invoke(null, new object[]
            {
                new Object[] { _target }, "placementKey", "rewarded", _configuration,
                targets, context, new AdvertisingPlacementIdAttribute()
            });
        }

        private static void SetString(Object target, string path, string value)
        {
            SerializedObject owner = new SerializedObject(target);
            owner.FindProperty(path).stringValue = value;
            owner.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
