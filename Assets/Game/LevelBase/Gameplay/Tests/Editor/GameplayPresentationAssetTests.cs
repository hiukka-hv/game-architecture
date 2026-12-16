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
        private const string ScenePath = "Assets/Game/LevelBase/Gameplay/Scenes/Gameplay.unity";
        private const string LosePopupPath =
            "Assets/Game/LevelBase/Gameplay/Examples/Mission/Prefabs/Popups/Result/LosePopup.prefab";
        private const string ScreenPath =
            "Assets/Game/LevelBase/Gameplay/Flow/Prefabs/GameplayScreen.prefab";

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
                Assert.That(canvas.Find("GameplayScreen")?.GetComponent<GameplayScreenMount>(), Is.Not.Null);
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
        public void Screen_HasNoControlsOfItsOwn()
        {
            GameObject screen = AssetDatabase.LoadAssetAtPath<GameObject>(ScreenPath);

            Assert.That(screen.GetComponentsInChildren<UGuiActionButtonView>(true), Is.Empty,
                "Pause and return-to-menu belong to each mode's HUD.");
            Assert.That(screen.GetComponentInChildren<GameplaySceneContext>(true).ModeHudRoot, Is.Not.Null);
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
                "Assets/Game/LevelBase/Gameplay/Configs/GameplayLocalizationConfig.asset");
            foreach (LocalizationTable table in localization.CreateTables())
            {
                Assert.That(table.Entries.ContainsKey(label.LocalizationKey), Is.True, table.Locale);
            }
        }

        [Test]
        public void MissionHud_OffersPauseAndReturnToMenuThroughTheGameplayControls()
        {
            GameObject hud = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Game/LevelBase/Gameplay/Examples/Mission/Prefabs/Hud/MissionHud.prefab");
            var controls = new SerializedObject(hud.GetComponent<GameplayControlButtons>());
            var pause = (Component)controls.FindProperty("pauseButton").objectReferenceValue;
            var back = (Component)controls.FindProperty("returnToMenuButton").objectReferenceValue;

            Assert.That(pause.gameObject.name, Is.EqualTo("PauseButton"));
            Assert.That(back.gameObject.name, Is.EqualTo("ReturnToMenuButton"));
            Assert.That(back.GetComponentInChildren<UnityLocalizedText>(true).LocalizationKey,
                Is.EqualTo("ui.gameplay.back"));
            Assert.That(pause.GetComponentInChildren<UnityLocalizedText>(true).LocalizationKey,
                Is.EqualTo("ui.gameplay.pause"));
        }
    }
}
