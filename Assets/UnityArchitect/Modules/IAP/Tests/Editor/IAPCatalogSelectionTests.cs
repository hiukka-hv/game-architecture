using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.IAP;
using UnityArchitect.Platforms.Unity.IAP.Editor;

namespace UnityArchitect.IAP.Tests
{
    public sealed class IAPCatalogSelectionTests
    {
        private IAPCatalog _catalog;
        private IAPCatalog _target;
        private IAPConfiguration _configuration;
        private const string TargetPath = "entries.Array.data[0].id";

        [SetUp]
        public void SetUp()
        {
            _catalog = ScriptableObject.CreateInstance<IAPCatalog>();
            _target = ScriptableObject.CreateInstance<IAPCatalog>();
            _configuration = ScriptableObject.CreateInstance<IAPConfiguration>();
            SetEntries(_catalog, "product.a", "product.b");
            SetEntries(_target, "old.a", "old.b");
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
            IAPCatalogEditorUtility.Invalidate();
        }

        [Test]
        public void Selection_WhenValid_IsScopedAndSupportsUndo()
        {
            Assert.That(Select("product.b", new EditorUiSelectionSnapshot(_target),
                new EditorUiSelectionSnapshot(_configuration, _catalog)), Is.True);
            Assert.That(_target.Entries[0].Id, Is.EqualTo("product.b"));
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            Assert.That(_target.Entries[0].Id, Is.EqualTo("old.a"));
        }

        [TestCase("deleted")]
        [TestCase("duplicate")]
        [TestCase("owner")]
        [TestCase("reordered")]
        public void Selection_WhenInputsChange_PreservesTarget(string change)
        {
            EditorUiSelectionSnapshot target = new EditorUiSelectionSnapshot(_target);
            EditorUiSelectionSnapshot context = new EditorUiSelectionSnapshot(_configuration, _catalog);
            if (change == "deleted")
            {
                SetEntries(_catalog, "product.a");
            }
            else if (change == "duplicate")
            {
                SetEntries(_catalog, "product.b", "product.b");
            }
            else if (change == "owner")
            {
                SerializedObject owner = new SerializedObject(_configuration);
                owner.FindProperty("catalog").objectReferenceValue = _target;
                owner.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                SerializedObject owner = new SerializedObject(_target);
                owner.FindProperty("entries").MoveArrayElement(0, 1);
                owner.ApplyModifiedPropertiesWithoutUndo();
            }

            string before = EditorJsonUtility.ToJson(_target);
            Assert.That(Select("product.b", target, context), Is.False);
            Assert.That(EditorJsonUtility.ToJson(_target), Is.EqualTo(before));
        }

        [Test]
        public void Selection_WhenIdBelongsToAnotherCatalog_RejectsIt()
        {
            Assert.That(Select("old.a", new EditorUiSelectionSnapshot(_target),
                new EditorUiSelectionSnapshot(_configuration, _catalog)), Is.False);
            Assert.That(_target.Entries[0].Id, Is.EqualTo("old.a"));
        }

        [Test]
        public void Scope_WhenIndependentCatalogsReuseId_DoesNotMarkDuplicate()
        {
            IAPCatalogEditorUtility.ProductOption[] source =
            {
                new IAPCatalogEditorUtility.ProductOption("shared", "A", "", "", 2, _catalog),
                new IAPCatalogEditorUtility.ProductOption("shared", "B", "", "", 2, _target)
            };
            IAPCatalogEditorUtility.Invalidate();
            IAPCatalogEditorUtility.ProductOption[] scoped =
                IAPCatalogEditorUtility.ScopeOptions(_catalog, source);
            Assert.That(scoped.Length, Is.EqualTo(1));
            Assert.That(scoped[0].MatchCount, Is.EqualTo(1));
        }

        [Test]
        public void Selection_WhenSecondTargetChanges_DoesNotPartiallyWrite()
        {
            Object[] targets = { _target, _catalog };
            EditorUiSelectionSnapshot snapshot = new EditorUiSelectionSnapshot(targets);
            EditorUiSelectionSnapshot context = new EditorUiSelectionSnapshot(_configuration, _catalog);
            SetEntries(_catalog, "changed");
            Assert.That(IAPProductIdPropertyDrawer.ApplySelection(targets, TargetPath,
                "product.b", _configuration, snapshot, context), Is.False);
            Assert.That(_target.Entries[0].Id, Is.EqualTo("old.a"));
        }

        private bool Select(string id, EditorUiSelectionSnapshot target, EditorUiSelectionSnapshot context)
        {
            return IAPProductIdPropertyDrawer.ApplySelection(new Object[] { _target }, TargetPath,
                id, _configuration, target, context);
        }

        private static void SetEntries(IAPCatalog catalog, params string[] ids)
        {
            SerializedObject owner = new SerializedObject(catalog);
            SerializedProperty entries = owner.FindProperty("entries");
            entries.arraySize = ids.Length;
            for (int index = 0; index < ids.Length; index++)
            {
                entries.GetArrayElementAtIndex(index).FindPropertyRelative("id").stringValue = ids[index];
            }

            owner.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
