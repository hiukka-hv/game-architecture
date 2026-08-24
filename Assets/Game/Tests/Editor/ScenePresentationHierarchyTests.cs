using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace Game.Tests
{
    public sealed class ScenePresentationHierarchyTests
    {
        [TestCase(
            "Assets/Game/Scenes/Application/Loading.unity",
            "StartupLoadingSceneRoot",
            "StartupLoadingCanvas")]
        [TestCase(
            "Assets/Game/Scenes/Application/NavigationLoading.unity",
            "NavigationLoadingSceneRoot",
            "NavigationLoadingCanvas")]
        [TestCase(
            "Assets/Game/Scenes/Application/Splash.unity",
            "SplashSceneRoot",
            "SplashCanvas")]
        public void PresentationScene_WhenImported_UsesNamedRoleFolders(
            string scenePath,
            string sceneRootName,
            string canvasName)
        {
            UnityScene scene =
                EditorSceneManager.OpenPreviewScene(scenePath);

            try
            {
                Transform sceneRoot = RequireRoot(scene, sceneRootName);
                Transform presentation =
                    sceneRoot.Find("PresentationRoot");

                Assert.That(presentation, Is.Not.Null);
                Assert.That(
                    presentation.Find(canvasName),
                    Is.Not.Null);
                Assert.That(
                    sceneRoot.Find("ViewRoot"),
                    Is.Null,
                    "Hierarchy objects use role names; ViewRoot remains a " +
                    "component contract only.");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void MenuAndGameplay_WhenImported_SeparateServicesAndCanvas()
        {
            AssertFeatureScene(
                "Assets/Game/Scenes/Application/Menu.unity",
                "MenuSceneRoot",
                "MenuServices",
                "MenuCanvas",
                "MenuScreen");
            AssertFeatureScene(
                "Assets/Game/Features/Gameplay/Scenes/Gameplay.unity",
                "GameplaySceneRoot",
                "GameplayServices",
                "GameplayCanvas",
                "GameplayScreen");
        }

        private static void AssertFeatureScene(
            string scenePath,
            string sceneRootName,
            string servicesName,
            string canvasName,
            string presentationName)
        {
            UnityScene scene =
                EditorSceneManager.OpenPreviewScene(scenePath);

            try
            {
                Transform sceneRoot = RequireRoot(scene, sceneRootName);
                Transform services = sceneRoot.Find(servicesName);
                Transform canvas = sceneRoot.Find(canvasName);

                Assert.That(services, Is.Not.Null);
                Assert.That(canvas, Is.Not.Null);
                Assert.That(canvas.Find(presentationName), Is.Not.Null);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static Transform RequireRoot(
            UnityScene scene,
            string rootName)
        {
            GameObject root = scene
                .GetRootGameObjects()
                .SingleOrDefault(value => value.name == rootName);
            Assert.That(root, Is.Not.Null, $"Missing root '{rootName}'.");
            return root.transform;
        }
    }
}
