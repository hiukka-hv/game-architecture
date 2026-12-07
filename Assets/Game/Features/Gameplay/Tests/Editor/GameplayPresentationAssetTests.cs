using System.Linq;
using Game.Gameplay;
using Game.Mission;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Systems.Localization;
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
        private const string LosePopupPath =
            "Assets/Game/Features/Mission/Presentation/Prefabs/Popups/Result/LosePopup.prefab";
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
        public void LosePopup_RetryButtonIsAssignedAndLocalizedInEveryLocale()
        {
            GameObject popup = AssetDatabase.LoadAssetAtPath<GameObject>(LosePopupPath);
            var view = popup.GetComponentInChildren<LosePopupView>(true);
            var retry = new SerializedObject(view).FindProperty("retryButton").objectReferenceValue as Component;

            Assert.That(retry, Is.Not.Null);
            Assert.That(retry.gameObject.name, Is.EqualTo("RetryButton"));
            UnityLocalizedText label = retry.GetComponentInChildren<UnityLocalizedText>(true);
            Assert.That(label.LocalizationKey, Is.EqualTo("ui.gameplay.result.retry"));
            var localization = AssetDatabase.LoadAssetAtPath<LocalizationConfig>(
                "Assets/Game/Features/Gameplay/Configs/GameplayLocalizationConfig.asset");
            foreach (LocalizationTable table in localization.CreateTables())
            {
                Assert.That(table.Entries.ContainsKey(label.LocalizationKey), Is.True, table.Locale);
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
