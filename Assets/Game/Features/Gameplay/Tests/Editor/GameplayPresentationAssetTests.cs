using System.Linq;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Platforms.Unity.UGUI.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace Game.Tests.Gameplay
{
    public sealed class GameplayPresentationAssetTests
    {
        private const string ScenePath = "Assets/Game/Features/Gameplay/Scenes/Gameplay.unity";
        private const string ScreenPath =
            "Assets/Game/Features/Gameplay/Presentation/Prefabs/GameplayScreen.prefab";

        [Test]
        public void Scene_WhenImported_SeparatesServicesAndScalesItsCanvas()
        {
            UnityScene scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                Transform root = scene.GetRootGameObjects().Single(item => item.name == "GameplaySceneRoot").transform;
                Transform canvas = root.Find("GameplayCanvas");

                Assert.That(root.Find("GameplayServices"), Is.Not.Null);
                Assert.That(canvas, Is.Not.Null);
                Assert.That(canvas.Find("GameplayScreen"), Is.Not.Null);
                Assert.That(canvas.GetComponents<UGuiAdaptiveCanvasScaler>(), Has.Length.EqualTo(1));
                Assert.That(canvas.GetComponent<CanvasScaler>().screenMatchMode,
                    Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void Screen_ReturnButtonOverridesNestedBinding()
        {
            GameObject screen = AssetDatabase.LoadAssetAtPath<GameObject>(ScreenPath);
            Transform returnButton = screen.transform.Find("View/VisualRoot/ReturnToMenuButton");

            Assert.That(returnButton, Is.Not.Null);
            UnityLocalizedText binding = returnButton.GetComponentInChildren<UnityLocalizedText>(true);
            Assert.That(binding, Is.Not.Null);
            Assert.That(binding.LocalizationKey, Is.EqualTo("ui.gameplay.back"));
        }
    }
}
