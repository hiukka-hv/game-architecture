using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityArchitect.Platforms.Unity.UGUI.Presentation;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace Game.Tests
{
    public sealed class ScenePresentationHierarchyTests
    {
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
                    presentation.Find("MvpScope/Presenter"),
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

        [TestCase(
            "Assets/Game/Scenes/Application/Loading.unity",
            "StartupLoadingSceneRoot",
            "StartupLoadingCanvas",
            "StartupLoadingScreen")]
        [TestCase(
            "Assets/Game/Scenes/Application/NavigationLoading.unity",
            "NavigationLoadingSceneRoot",
            "NavigationLoadingCanvas",
            "NavigationLoadingScreen")]
        public void LoadingScene_WhenImported_UsesReusableSafeAreaScreen(
            string scenePath,
            string sceneRootName,
            string canvasName,
            string screenName)
        {
            UnityScene scene =
                EditorSceneManager.OpenPreviewScene(scenePath);

            try
            {
                Transform sceneRoot = RequireRoot(scene, sceneRootName);
                Transform canvas = sceneRoot.Find(canvasName);
                Transform screen = canvas?.Find(screenName);
                Transform visual = screen?
                    .Find("View/VisualRoot");

                Assert.That(canvas, Is.Not.Null);
                Assert.That(screen, Is.Not.Null);
                Assert.That(visual, Is.Not.Null);
                Assert.That(visual.Find("Background"), Is.Not.Null);
                Assert.That(
                    visual.Find("SafeArea/Content/Progress/ProgressBar/Fill"),
                    Is.Not.Null);
                Assert.That(
                    visual.Find("SafeArea/Content/Progress/Message"),
                    Is.Not.Null);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [TestCase(
            "Assets/Game/Scenes/Application/Bootstrap.unity",
            "BootstrapSceneRoot/ScenePresentation/TransitionCanvas")]
        [TestCase(
            "Assets/Game/Scenes/Application/Splash.unity",
            "SplashSceneRoot/PresentationRoot/SplashCanvas")]
        [TestCase(
            "Assets/Game/Scenes/Application/Loading.unity",
            "StartupLoadingSceneRoot/StartupLoadingCanvas")]
        [TestCase(
            "Assets/Game/Scenes/Application/NavigationLoading.unity",
            "NavigationLoadingSceneRoot/NavigationLoadingCanvas")]
        [TestCase(
            "Assets/Game/Scenes/Application/Menu.unity",
            "MenuSceneRoot/MenuCanvas")]
        [TestCase(
            "Assets/Game/Features/Gameplay/Scenes/Gameplay.unity",
            "GameplaySceneRoot/GameplayCanvas")]
        public void SceneCanvas_WhenImported_UsesAdaptiveExpandScaling(
            string scenePath,
            string canvasPath)
        {
            UnityScene scene =
                EditorSceneManager.OpenPreviewScene(scenePath);

            try
            {
                Transform canvasTransform = FindPath(scene, canvasPath);
                CanvasScaler scaler =
                    canvasTransform.GetComponent<CanvasScaler>();

                Assert.That(scaler, Is.Not.Null);
                Assert.That(
                    canvasTransform.GetComponents<
                        UGuiAdaptiveCanvasScaler>(),
                    Has.Length.EqualTo(1));
                Assert.That(
                    scaler.screenMatchMode,
                    Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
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

        private static Transform FindPath(
            UnityScene scene,
            string path)
        {
            string[] segments = path.Split('/');
            Transform current = RequireRoot(scene, segments[0]);

            for (int index = 1; index < segments.Length; index++)
            {
                current = current.Find(segments[index]);
                Assert.That(
                    current,
                    Is.Not.Null,
                    $"Missing scene path '{path}'.");
            }

            return current;
        }
    }
}
