using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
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
