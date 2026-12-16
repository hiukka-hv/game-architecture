using System.Linq;
using Game.Splash;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Platforms.Unity.UGUI.Presentation;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace Game.Tests
{
    public sealed class ScenePresentationHierarchyTests
    {
        [Test]
        public void Splash_WhenImported_MountsSplashScreenPrefab()
        {
            const string prefabPath = "Assets/Game/Shell/Splash/Prefabs/SplashScreen.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Assert.That(prefab, Is.Not.Null);
            Assert.That(prefab.transform.Find("MvpScope/Presenter"), Is.Not.Null);
            AssertAdaptiveExpandScaling(prefab.transform.Find("SplashCanvas"));
            Assert.That(prefab.GetComponentsInChildren<UnitySceneServiceInstaller>(true), Is.Empty);

            UnityScene scene =
                EditorSceneManager.OpenPreviewScene("Assets/Game/Shell/Splash/Scenes/Splash.unity");

            try
            {
                Transform sceneRoot = RequireRoot(scene, "SplashSceneRoot");
                SplashScreenMount mount = sceneRoot.GetComponentInChildren<SplashScreenMount>(true);
                Assert.That(mount, Is.Not.Null);
                Assert.That(
                    new SerializedObject(mount).FindProperty("defaultPrefab").objectReferenceValue,
                    Is.EqualTo(prefab));
                Assert.That(sceneRoot.GetComponentsInChildren<Canvas>(true), Is.Empty);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [TestCase(
            "Assets/Game/Shell/Loading/Scenes/Loading.unity",
            "StartupLoadingSceneRoot",
            "StartupLoadingCanvas",
            "StartupLoadingScreen")]
        [TestCase(
            "Assets/Game/Shell/Loading/Scenes/NavigationLoading.unity",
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
            "Assets/Game/Shell/Bootstrap/Scenes/Bootstrap.unity",
            "BootstrapSceneRoot/ScenePresentation/TransitionCanvas")]
        [TestCase(
            "Assets/Game/Shell/Loading/Scenes/Loading.unity",
            "StartupLoadingSceneRoot/StartupLoadingCanvas")]
        [TestCase(
            "Assets/Game/Shell/Loading/Scenes/NavigationLoading.unity",
            "NavigationLoadingSceneRoot/NavigationLoadingCanvas")]
        [TestCase(
            "Assets/Game/Shell/Menu/Scenes/Menu.unity",
            "MenuSceneRoot/MenuCanvas")]
        public void SceneCanvas_WhenImported_UsesAdaptiveExpandScaling(
            string scenePath,
            string canvasPath)
        {
            UnityScene scene =
                EditorSceneManager.OpenPreviewScene(scenePath);

            try
            {
                AssertAdaptiveExpandScaling(FindPath(scene, canvasPath));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void Menu_WhenImported_SeparatesServicesAndCanvas()
        {
            AssertFeatureScene(
                "Assets/Game/Shell/Menu/Scenes/Menu.unity",
                "MenuSceneRoot",
                "MenuServices",
                "MenuCanvas",
                "MenuScreen");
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

        private static void AssertAdaptiveExpandScaling(Transform canvasTransform)
        {
            Assert.That(canvasTransform, Is.Not.Null);
            CanvasScaler scaler = canvasTransform.GetComponent<CanvasScaler>();
            Assert.That(scaler, Is.Not.Null);
            Assert.That(canvasTransform.GetComponents<UGuiAdaptiveCanvasScaler>(), Has.Length.EqualTo(1));
            Assert.That(scaler.screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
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
