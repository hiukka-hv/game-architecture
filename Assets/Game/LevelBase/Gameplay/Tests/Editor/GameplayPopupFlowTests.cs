using System.Linq;
using Game.Gameplay;
using Game.Mission;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Platforms.Unity.Presentation;
using UnityArchitect.Platforms.Unity.UINavigation;

namespace Game.Tests.Gameplay
{
    public sealed class GameplayPopupFlowTests
    {
        [TestCase(
            "Assets/Game/LevelBase/Gameplay/Flow/Pause/Prefabs/" +
            "PausePopup.prefab",
            typeof(PausePopupView),
            typeof(PausePopupPresenterBinder))]
        [TestCase(
            "Assets/Game/LevelBase/Gameplay/Examples/Mission/Prefabs/" +
            "Popups/Result/WinPopup.prefab",
            typeof(WinPopupView),
            typeof(WinPopupPresenterBinder))]
        [TestCase(
            "Assets/Game/LevelBase/Gameplay/Examples/Mission/Prefabs/" +
            "Popups/Result/LosePopup.prefab",
            typeof(LosePopupView),
            typeof(LosePopupPresenterBinder))]
        [TestCase(
            "Assets/Game/LevelBase/Gameplay/Flow/Result/Prefabs/" +
            "LevelResultPopup.prefab",
            typeof(LevelResultPopupView),
            typeof(LevelResultPopupPresenterBinder))]
        public void GameplayPopup_WhenImported_HasScopedNavigationComposition(
            string path,
            System.Type viewType,
            System.Type binderType)
        {
            GameObject popup = AssetDatabase.LoadAssetAtPath<GameObject>(path);

            Assert.That(popup, Is.Not.Null);
            Assert.That(
                popup.GetComponent<UnityUINavigationPopup>(),
                Is.Not.Null);
            Assert.That(popup.GetComponent<UnityUIScope>(), Is.Not.Null);
            Assert.That(
                popup.GetComponent<UnityUINavigationScopeLifecycleBridge>(),
                Is.Not.Null);
            Assert.That(
                popup.GetComponentsInChildren(viewType, true),
                Has.Length.EqualTo(1));
            Assert.That(
                popup.GetComponentsInChildren(binderType, true),
                Has.Length.EqualTo(1));
            Assert.That(
                popup.GetComponentsInChildren<ViewRoot>(true),
                Has.Length.EqualTo(1));

            Transform[] transforms =
                popup.GetComponentsInChildren<Transform>(true);
            Assert.That(
                transforms.Single(value => value.name == "View").gameObject
                    .activeSelf,
                Is.False);
            Assert.That(
                transforms.Single(value => value.name == "Presenter")
                    .parent.name,
                Is.EqualTo("MvpScope"));
        }

        [Test]
        public void PausePopup_WhenImported_WiresResumeHomeAndRetry()
        {
            GameObject popup = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Game/LevelBase/Gameplay/Flow/Pause/Prefabs/PausePopup.prefab");
            PausePopupView view = popup.GetComponentInChildren<PausePopupView>(true);

            Assert.DoesNotThrow(view.ValidateConfiguration);
            Assert.That(
                popup.GetComponentsInChildren<Transform>(true).Count(value => value.name == "RetryButton"),
                Is.EqualTo(1));
        }

        [Test]
        public void GameplayPopupCatalog_WhenImported_HasTheStableRoutes()
        {
            UINavigationCatalog catalog =
                AssetDatabase.LoadAssetAtPath<UINavigationCatalog>(
                    "Assets/Game/LevelBase/Gameplay/Configs/" +
                    "GameplayUINavigationCatalog.asset");

            Assert.That(catalog, Is.Not.Null);
            Assert.DoesNotThrow(catalog.Validate);
            Assert.That(
                catalog.Entries.Select(value => value.Route),
                Is.EquivalentTo(new[]
                {
                    "gameplay.pause",
                    "gameplay.level-result",
                }));
        }

        [Test]
        public void LosePopup_WhenImported_OffersRetryAndHasNoReward()
        {
            GameObject popup = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Game/LevelBase/Gameplay/Examples/Mission/Prefabs/" +
                "Popups/Result/LosePopup.prefab");

            LosePopupView view = popup.GetComponentInChildren<LosePopupView>(true);
            LosePopupPresenterBinder binder = popup.GetComponentInChildren<LosePopupPresenterBinder>(true);

            Assert.That(view, Is.Not.Null);
            Assert.That(binder, Is.Not.Null);
            Assert.That(new SerializedObject(binder).FindProperty("view").objectReferenceValue, Is.SameAs(view));
            Assert.That(new SerializedObject(binder).FindProperty("navigationTarget").objectReferenceValue,
                Is.SameAs(popup.GetComponent<ResultPopupNavigationTarget>()));
            Assert.That(new SerializedObject(view).FindProperty("retryButton").objectReferenceValue, Is.Not.Null);
            Assert.That(view.transform.Find("VisualRoot/RewardButton"), Is.Null);
            Assert.That(view.transform.Find("VisualRoot/RewardStatusText"), Is.Null);
            Assert.DoesNotThrow(view.ValidateConfiguration);
        }

        [Test]
        public void WinPopup_WhenImported_UsesTypedMissionResultPayload()
        {
            GameObject popup = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Game/LevelBase/Gameplay/Examples/Mission/Prefabs/" +
                "Popups/Result/WinPopup.prefab");

            Assert.That(popup, Is.Not.Null);
            ResultPopupNavigationTarget navigationTarget =
                popup.GetComponent<ResultPopupNavigationTarget>();
            WinPopupPresenterBinder binder =
                popup.GetComponentInChildren<
                    WinPopupPresenterBinder>(true);

            Assert.That(navigationTarget, Is.Not.Null);
            Assert.That(binder, Is.Not.Null);
            Assert.That(
                new SerializedObject(binder)
                    .FindProperty("navigationTarget")
                    .objectReferenceValue,
                Is.SameAs(navigationTarget));

            WinPopupView view = popup.GetComponentInChildren<
                WinPopupView>(true);
            Assert.That(view, Is.Not.Null);
            SerializedObject serializedView = new SerializedObject(view);
            Assert.That(
                serializedView.FindProperty("rewardStatusText")
                    .objectReferenceValue,
                Is.Not.Null);
            Assert.That(
                serializedView.FindProperty("rewardButton")
                    .objectReferenceValue,
                Is.Not.Null);
            Assert.That(
                view.transform.Find("VisualRoot/RewardStatusText"),
                Is.Not.Null);
            Assert.That(
                view.transform.Find("VisualRoot/RewardButton"),
                Is.Not.Null);
            Assert.That(
                view.transform
                    .Find("VisualRoot/RewardStatusText")
                    .GetComponent<UnityLocalizedText>()
                    .LocalizationKey,
                Is.EqualTo("ui.gameplay.result.reward_ready"));
            Assert.That(
                view.transform
                    .Find("VisualRoot/RewardButton")
                    .GetComponentInChildren<UnityLocalizedText>(true)
                    .LocalizationKey,
                Is.EqualTo("ui.gameplay.result.reward_claim"));
            Assert.DoesNotThrow(view.ValidateConfiguration);
        }
    }
}
