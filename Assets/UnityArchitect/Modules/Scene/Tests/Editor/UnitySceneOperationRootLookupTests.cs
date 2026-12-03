using System;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using System.Threading;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace UnityArchitect.Platforms.Unity.Scene.Tests
{
    [TestFixture]
    public sealed class UnitySceneOperationRootLookupTests
    {
        private UnityScene _scene;

        [SetUp]
        public void SetUp()
        {
            _scene = EditorSceneManager.NewPreviewScene();
        }

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.ClosePreviewScene(_scene);
        }

        // Objects must be created in the preview scene, which the Editor keeps separate from the open scenes.
        private GameObject Create(string name)
        {
            GameObject created = new GameObject(name);
            SceneManager.MoveGameObjectToScene(created, _scene);
            return created;
        }

        [Test]
        public void FindRequiredSceneRoot_WhenSceneHasOneRoot_ReturnsItEvenWhenNested()
        {
            GameObject parent = Create("Parent");
            GameObject child = new GameObject("Child");
            child.transform.SetParent(parent.transform);
            TestSceneRoot root = child.AddComponent<TestSceneRoot>();

            Assert.That(UnitySceneOperation.FindRequiredSceneRoot(_scene, "menu"), Is.SameAs(root));
        }

        [Test]
        public void FindRequiredSceneRoot_WhenSceneHasNoRoot_NamesTheScene()
        {
            Create("Empty");

            Assert.That(
                () => UnitySceneOperation.FindRequiredSceneRoot(_scene, "menu"),
                Throws.InvalidOperationException.With.Message.Contains("menu").And.Message.Contains("does not contain"));
        }

        [Test]
        public void FindRequiredSceneRoot_WhenSceneHasTwoRoots_Fails()
        {
            Create("A").AddComponent<TestSceneRoot>();
            Create("B").AddComponent<TestSceneRoot>();

            Assert.That(
                () => UnitySceneOperation.FindRequiredSceneRoot(_scene, "menu"),
                Throws.InvalidOperationException.With.Message.Contains("more than one"));
        }

        public sealed class TestSceneRoot : MonoBehaviour, ISceneRoot
        {
            public bool IsInitialized => false;

            public bool IsEntered => false;

            public UniTask InitializeAsync(IServiceProvider serviceProvider, CancellationToken cancellationToken = default)
            {
                return UniTask.CompletedTask;
            }

            public UniTask EnterAsync(CancellationToken cancellationToken = default)
            {
                return UniTask.CompletedTask;
            }

            public UniTask ExitAsync(CancellationToken cancellationToken = default)
            {
                return UniTask.CompletedTask;
            }

            public UniTask ShutdownAsync(CancellationToken cancellationToken = default)
            {
                return UniTask.CompletedTask;
            }
        }
    }
}
