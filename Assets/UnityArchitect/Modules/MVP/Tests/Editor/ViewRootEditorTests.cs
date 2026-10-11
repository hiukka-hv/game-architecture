using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityArchitect.Platforms.Unity.MVP.Editor;

namespace UnityArchitect.Platforms.Unity.MVP.Tests
{
    public sealed class ViewRootEditorTests
    {
        private readonly List<Object> _objects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int index = _objects.Count - 1; index >= 0; index--)
            {
                if (_objects[index] != null)
                {
                    Object.DestroyImmediate(_objects[index]);
                }
            }

            _objects.Clear();
            Undo.ClearAll();
        }

        [UnityTest]
        public IEnumerator ValidationSnapshot_WhenHierarchyOrUndoChanges_TracksCurrentOwnership()
        {
            ViewRoot root = CreateViewRoot("Snapshot Root");
            GameObject child = CreateObject("Child", root.transform);
            child.AddComponent<TestBinder>();
            UnityEditor.Editor editor = CreateEditor(root);
            yield return null;
            InvokeSnapshot(editor, "RefreshSnapshot");
            object first = ReadSnapshot(editor);
            Assert.That((ICollection)first, Has.Count.EqualTo(1));
            for (int index = 0; index < 10; index++)
            {
                InvokeSnapshot(editor, "CheckSourceVersion");
                InvokeSnapshot(editor, "RefreshSnapshot");
                Assert.That(ReadSnapshot(editor), Is.SameAs(first));
            }

            InvokeCollectBinders(editor, root);
            InvokeSnapshot(editor, "RefreshSnapshot");
            Assert.That((ICollection)ReadSnapshot(editor), Is.Empty);
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            InvokeSnapshot(editor, "RefreshSnapshot");
            Assert.That((ICollection)ReadSnapshot(editor), Has.Count.EqualTo(1));

            ViewRoot nested = Undo.AddComponent<ViewRoot>(child);
            yield return null;
            yield return null;
            InvokeSnapshot(editor, "RefreshSnapshot");
            Assert.That((ICollection)ReadSnapshot(editor), Is.Empty);
            Undo.DestroyObjectImmediate(nested);
            yield return null;
            yield return null;
            InvokeSnapshot(editor, "RefreshSnapshot");
            Assert.That((ICollection)ReadSnapshot(editor), Has.Count.EqualTo(1));

            GameObject outside = CreateObject("Outside", null);
            child.transform.SetParent(outside.transform);
            Assert.That(child.transform.IsChildOf(root.transform), Is.False);
            // A script that bypasses Unity's undoable change stream can request
            // the same explicit refresh used by Validate View Root.
            InvokeSnapshot(editor, "QueueRefresh");
            InvokeSnapshot(editor, "RefreshSnapshot");
            Assert.That((ICollection)ReadSnapshot(editor), Is.Empty);
            Undo.IncrementCurrentGroup();
            Undo.SetTransformParent(child.transform, root.transform, "Restore Test Binder");
            double deadline = EditorApplication.timeSinceStartup + 3d;
            while (((ICollection)ReadSnapshot(editor)).Count != 1 &&
                   EditorApplication.timeSinceStartup < deadline)
            {
                yield return null;
            }
            Assert.That((ICollection)ReadSnapshot(editor), Has.Count.EqualTo(1));
            Undo.PerformUndo();
            InvokeSnapshot(editor, "RefreshSnapshot");
            Assert.That((ICollection)ReadSnapshot(editor), Is.Empty);
        }

        [Test]
        public void ValidationSnapshot_WhenDisabled_DropsQueuedWorkAndCanReopen()
        {
            ViewRoot root = CreateViewRoot("Root");
            UnityEditor.Editor editor = CreateEditor(root);
            InvokeSnapshot(editor, "OnDisable");
            InvokeSnapshot(editor, "QueueRefresh");
            InvokeSnapshot(editor, "RefreshSnapshot");
            Assert.That(ReadSnapshot(editor), Is.Null);
            Assert.That(EditorApplication.delayCall == null ||
                System.Array.TrueForAll(EditorApplication.delayCall.GetInvocationList(),
                    callback => !ReferenceEquals(callback.Target, editor)), Is.True);
            InvokeSnapshot(editor, "OnEnable");
            InvokeSnapshot(editor, "RefreshSnapshot");
            Assert.That((ICollection)ReadSnapshot(editor), Is.Empty);
        }

        private static void InvokeSnapshot(UnityEditor.Editor editor, string method)
        {
            typeof(ViewRootEditor).GetMethod(method,
                BindingFlags.Instance | BindingFlags.NonPublic).Invoke(editor, null);
        }

        private static object ReadSnapshot(UnityEditor.Editor editor)
        {
            return typeof(ViewRootEditor).GetField("_messages",
                BindingFlags.Instance | BindingFlags.NonPublic).GetValue(editor);
        }

        [TestCase(false, false, false, true)]
        [TestCase(true, false, false, false)]
        [TestCase(false, true, false, false)]
        [TestCase(false, false, true, false)]
        public void CanAuthor_WhenEditorBusy_RejectsMutation(
            bool playing, bool compiling, bool updating, bool expected)
        {
            MethodInfo method = typeof(ViewRootEditor).GetMethod("CanAuthor",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(method, Is.Not.Null);
            Assert.That(method.Invoke(null, new object[] { playing, compiling, updating }), Is.EqualTo(expected));
        }

        [Test]
        public void CollectBinders_WhenRepeated_IsIdempotentAndSkipsNestedRoot()
        {
            ViewRoot viewRoot = CreateViewRoot("Root");
            TestBinder rootBinder =
                viewRoot.gameObject.AddComponent<TestBinder>();
            GameObject child = CreateObject("Child", viewRoot.transform);
            TestBinder childBinder = child.AddComponent<TestBinder>();
            GameObject nested = CreateObject("Nested", viewRoot.transform);
            nested.AddComponent<ViewRoot>();
            nested.AddComponent<TestBinder>();
            UnityEditor.Editor editor = CreateEditor(viewRoot);

            InvokeCollectBinders(editor, viewRoot);
            InvokeCollectBinders(editor, viewRoot);

            SerializedObject serialized = new SerializedObject(viewRoot);
            SerializedProperty binders = serialized.FindProperty("binders");
            Assert.That(binders.arraySize, Is.EqualTo(2));
            Assert.That(
                binders.GetArrayElementAtIndex(0).objectReferenceValue,
                Is.SameAs(rootBinder));
            Assert.That(
                binders.GetArrayElementAtIndex(1).objectReferenceValue,
                Is.SameAs(childBinder));
        }

        [Test]
        public void Validate_WithOwnershipErrors_ReportsActionableMessages()
        {
            ViewRoot viewRoot = CreateViewRoot("Root");
            TestBinder assigned =
                viewRoot.gameObject.AddComponent<TestBinder>();
            GameObject missingObject =
                CreateObject("Missing", viewRoot.transform);
            missingObject.AddComponent<TestBinder>();
            GameObject nested = CreateObject("Nested", viewRoot.transform);
            nested.AddComponent<ViewRoot>();
            TestBinder nestedBinder = nested.AddComponent<TestBinder>();
            SetBinders(
                viewRoot,
                null,
                assigned,
                assigned,
                nestedBinder);
            SerializedObject serialized = new SerializedObject(viewRoot);

            IReadOnlyList<string> messages = InvokeValidate(
                viewRoot,
                serialized.FindProperty("binders"));

            Assert.That(
                messages,
                Has.Some.Contains("Binder element 0 is null"));
            Assert.That(
                messages,
                Has.Some.Contains("assigned more than once"));
            Assert.That(
                messages,
                Has.Some.Contains("belongs to ViewRoot 'Nested'"));
            Assert.That(
                messages,
                Has.Some.Contains("owned by this root but is not registered"));
        }

        [Test]
        public void CollectBinders_WhenUndone_RestoresPreviousList()
        {
            ViewRoot viewRoot = CreateViewRoot("Root");
            viewRoot.gameObject.AddComponent<TestBinder>();
            SetBinders(viewRoot);
            UnityEditor.Editor editor = CreateEditor(viewRoot);

            InvokeCollectBinders(editor, viewRoot);

            SerializedObject serialized = new SerializedObject(viewRoot);
            Assert.That(
                serialized.FindProperty("binders").arraySize,
                Is.EqualTo(1));

            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            serialized.Update();

            Assert.That(
                serialized.FindProperty("binders").arraySize,
                Is.Zero);
        }

        private ViewRoot CreateViewRoot(string name)
        {
            return CreateObject(name).AddComponent<ViewRoot>();
        }

        private GameObject CreateObject(
            string name,
            Transform parent = null)
        {
            GameObject value = new GameObject(name);
            _objects.Add(value);
            if (parent != null)
            {
                value.transform.SetParent(parent, false);
            }

            return value;
        }

        private UnityEditor.Editor CreateEditor(ViewRoot viewRoot)
        {
            UnityEditor.Editor editor =
                UnityEditor.Editor.CreateEditor(viewRoot);
            _objects.Add(editor);
            Assert.That(editor, Is.TypeOf<ViewRootEditor>());
            return editor;
        }

        private static void InvokeCollectBinders(
            UnityEditor.Editor editor,
            ViewRoot viewRoot)
        {
            MethodInfo method = typeof(ViewRootEditor).GetMethod(
                "CollectBinders",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            method.Invoke(editor, new object[] { viewRoot });
        }

        private static IReadOnlyList<string> InvokeValidate(
            ViewRoot viewRoot,
            SerializedProperty binders)
        {
            MethodInfo method = typeof(ViewRootEditor).GetMethod(
                "Validate",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            IEnumerable result = method.Invoke(
                null,
                new object[] { viewRoot, binders }) as IEnumerable;
            Assert.That(result, Is.Not.Null);
            List<string> messages = new List<string>();

            foreach (object message in result)
            {
                PropertyInfo property = message
                    .GetType()
                    .GetProperty("Message");
                Assert.That(property, Is.Not.Null);
                messages.Add((string)property.GetValue(message));
            }

            return messages;
        }

        private static void SetBinders(
            ViewRoot viewRoot,
            params PresenterBinder[] values)
        {
            SerializedObject serialized = new SerializedObject(viewRoot);
            SerializedProperty binders = serialized.FindProperty("binders");
            binders.arraySize = values.Length;

            for (int index = 0; index < values.Length; index++)
            {
                binders
                    .GetArrayElementAtIndex(index)
                    .objectReferenceValue = values[index];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private sealed class TestBinder : PresenterBinder
        {
            protected override IPresenter CreatePresenter(
                System.IServiceProvider serviceProvider)
            {
                return null;
            }
        }
    }
}
