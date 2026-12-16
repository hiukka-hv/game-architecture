using Game.ApplicationRouting;
using System.Linq;
using Game.Gameplay;
using Game.Mission;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Platforms.Unity.Presentation;
using UnityArchitect.Platforms.Unity.Presentation.MVP;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Platforms.Unity.UGUI.Presentation;
using UnityArchitect.Platforms.Unity.UINavigation;
using UnityArchitect.Systems.Localization;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace Game.Tests.Gameplay
{
    public sealed class GameplayCompositionTests
    {
        private const string GameplayScenePath =
            "Assets/Game/LevelBase/Gameplay/Scenes/Gameplay.unity";
        private const string GameplayScreenPath =
            "Assets/Game/LevelBase/Gameplay/Flow/Prefabs/" +
            "GameplayScreen.prefab";
        private const string Level01Path =
            "Assets/Game/LevelBase/Gameplay/Examples/Mission/Prefabs/Levels/" +
            "MissionLevel1.prefab";
        private const string GameplayConfigPath =
            "Assets/Game/LevelBase/Gameplay/Configs/Settings/GameplayConfig.asset";
        private const string SceneGroupPath =
            "Assets/AddressableAssetsData/AssetGroups/Scenes.asset";
        private const string ContentGroupPath =
            "Assets/AddressableAssetsData/AssetGroups/Gameplay.asset";

        [Test]
        public void GameplayScene_WhenImported_HasOneScopedPresentation()
        {
            UnityScene scene =
                EditorSceneManager.OpenPreviewScene(GameplayScenePath);

            try
            {
                UnitySceneRoot root = FindSingle<UnitySceneRoot>(scene);
                GameplayScreenMount mount = FindSingle<GameplayScreenMount>(scene);
                GameplayScreenConfig screenConfig = new SerializedObject(mount)
                    .FindProperty("config").objectReferenceValue as GameplayScreenConfig;
                Assert.That(screenConfig, Is.Not.Null);
                Assert.That(screenConfig.Prefab, Is.SameAs(LoadPrefab(GameplayScreenPath)));
                Assert.That(mount.transform.parent.name, Is.EqualTo("GameplayCanvas"));
                Assert.That(mount.transform.GetSiblingIndex(), Is.EqualTo(0), "The screen draws below PopupRoot.");
                PrefabUtility.InstantiatePrefab(screenConfig.Prefab, mount.transform);
                UnityLocalSceneServiceScope scope =
                    FindSingle<UnityLocalSceneServiceScope>(scene);
                GameplayView view = FindSingle<GameplayView>(scene);
                GameplayPresenterBinder binder =
                    FindSingle<GameplayPresenterBinder>(scene);
                GameplaySceneContext sceneContext =
                    FindSingle<GameplaySceneContext>(scene);
                UnityUIScope uiScope = FindSingle<UnityUIScope>(scene);
                UnityLocalizationScope localization =
                    FindSingle<UnityLocalizationScope>(scene);
                UnityMvpUiScopeParticipant participant =
                    FindSingle<UnityMvpUiScopeParticipant>(scene);
                UnityUINavigationInstaller navigation =
                    FindSingle<UnityUINavigationInstaller>(scene);
                UnityUINavigationScreen screen =
                    FindSingle<UnityUINavigationScreen>(scene);

                Assert.That(scope.transform.IsChildOf(root.transform), Is.True);
                Assert.That(binder.gameObject.name, Is.EqualTo("Presenter"));
                Assert.That(
                    binder.transform.parent.name,
                    Is.EqualTo("MvpScope"));
                Assert.That(uiScope.gameObject.name, Is.EqualTo("GameplayScreen"));
                Assert.That(
                    view.gameObject.name,
                    Is.EqualTo("View"));
                Assert.That(
                    view.transform.parent.name,
                    Is.EqualTo("GameplayScreen"));
                Assert.That(
                    view.gameObject,
                    Is.SameAs(localization.gameObject));
                Assert.That(
                    participant.gameObject.name,
                    Is.EqualTo("MvpScope"));
                Assert.That(
                    FindAll<EventSystem>(scene),
                    Is.Empty,
                    "Gameplay must use the persistent shared EventSystem.");
                Assert.That(screen.Route, Is.EqualTo("screens/gameplay"));
                SerializedObject serializedScreen =
                    new SerializedObject(screen);
                CanvasGroup screenCanvasGroup = serializedScreen
                    .FindProperty("canvasGroup")
                    .objectReferenceValue as CanvasGroup;
                GameObject screenVisualRoot = serializedScreen
                    .FindProperty("visualRoot")
                    .objectReferenceValue as GameObject;
                Assert.That(screenCanvasGroup, Is.Not.Null);
                Assert.That(screenVisualRoot, Is.Not.Null);
                Assert.That(
                    screenCanvasGroup.gameObject == screenVisualRoot ||
                    screenCanvasGroup.transform.IsChildOf(
                        screenVisualRoot.transform),
                    Is.True,
                    "The navigation CanvasGroup must belong to its visual " +
                    "root hierarchy.");
                Assert.That(
                    navigation.transform,
                    Is.SameAs(scope.transform));
                Assert.That(
                    scene.GetRootGameObjects()
                        .SelectMany(value =>
                            value.GetComponentsInChildren<Transform>(true))
                        .Single(value => value.name == "PopupRoot")
                        .parent.name,
                    Is.EqualTo("GameplayCanvas"));

                view.ValidateConfiguration();
                Assert.That(view.ContentRoot.name, Is.EqualTo("ContentRoot"));
                Assert.DoesNotThrow(sceneContext.ValidateConfiguration);
                Assert.That(
                    sceneContext.LevelRoot,
                    Is.SameAs(view.ContentRoot));

                Assert.That(
                    PrefabUtility.GetCorrespondingObjectFromSource(
                        uiScope.gameObject),
                    Is.SameAs(LoadPrefab(GameplayScreenPath)));

                SerializedObject serializedRoot =
                    new SerializedObject(root);
                Assert.That(
                    serializedRoot.FindProperty("lifecycleParticipants")
                        .arraySize,
                    Is.EqualTo(0),
                    "The mount adds the screen's participants when the scene starts.");
                Assert.That(
                    new SerializedObject(mount).FindProperty("participatesInLifecycle").boolValue,
                    Is.True);
                Assert.That(
                    screenConfig.Prefab.GetComponentsInChildren<UnitySceneServiceInstaller>(true),
                    Is.Empty);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void GameplayContent_WhenImported_IsAddressableAndLocalized()
        {
            GameObject level = LoadPrefab(Level01Path);
            GameplayConfig config =
                AssetDatabase.LoadAssetAtPath<GameplayConfig>(
                    GameplayConfigPath);
            Assert.That(config, Is.Not.Null);
            Assert.DoesNotThrow(config.Validate);
            Assert.That(
                config.Route.Id,
                Is.EqualTo("gameplay"));
            Assert.That(
                config.Route.Scene.Address,
                Is.EqualTo("Gameplay"));
            Assert.That(config.ReturnRoute, Is.Null, "Leaving a level follows the first route, so a game Menu replaces it.");
            ApplicationRoutingConfig routing = AssetDatabase.LoadAssetAtPath<ApplicationRoutingConfig>(
                "Assets/Game/Shell/Shared/Configs/Flow/ApplicationRoutingConfig.asset");
            Assert.That(config.ResolveReturnRoute(routing), Is.SameAs(routing.InitialRoute));
            MissionModeConfig mission = AssetDatabase.LoadAssetAtPath<MissionModeConfig>(
                "Assets/Game/LevelBase/Gameplay/Examples/Mission/Configs/MissionModeConfig.asset");
            Assert.That(mission, Is.Not.Null);
            Assert.DoesNotThrow(mission.Validate);
            Assert.That(mission.MissionConfig, Is.Not.Null);
            Assert.That(mission.MissionSnapshotChannel, Is.Not.Null);
            Assert.That(mission.RewardedAdPlacementId, Is.EqualTo("reward"));
            Assert.That(mission.RewardedAdCoinAmount, Is.EqualTo(25));
            Assert.That(config.PausePopupRoute, Is.EqualTo("gameplay.pause"));
            Assert.That(mission.WinPopupRoute, Is.EqualTo("gameplay.win"));
            Assert.That(mission.LosePopupRoute, Is.EqualTo("gameplay.lose"));
            Assert.That(
                mission.MissionConfig.EnergyOrbAddress,
                Is.EqualTo("EnergyOrb"));
            Assert.That(level.name, Is.EqualTo("MissionLevel1"));
            Assert.That(
                level.GetComponentsInChildren<Transform>(true)
                    .Any(value => value.name == "LevelTitleText"),
                Is.True);

            LocalizationConfig localization =
                AssetDatabase.LoadAssetAtPath<LocalizationConfig>(
                    "Assets/Game/LevelBase/Gameplay/Examples/Mission/Configs/MissionLocalizationConfig.asset");
            Assert.That(localization, Is.Not.Null);
            string[] rewardKeys =
            {
                "ui.gameplay.result.reward_claim",
                "ui.gameplay.result.reward_ready",
                "ui.gameplay.result.reward_received",
                "ui.gameplay.result.reward_claimed",
                "ui.gameplay.result.reward_unavailable",
                "ui.gameplay.result.reward_not_earned",
                "ui.gameplay.result.reward_failed",
            };
            foreach (LocalizationTable table in localization.CreateTables())
            {
                Assert.That(
                    rewardKeys.All(table.Entries.ContainsKey),
                    Is.True,
                    $"Locale '{table.Locale}' is missing a reward key.");
            }

            AssertAddressable(
                ContentGroupPath,
                "6f0fd1536069446f89bb649bcd72d902",
                "Gameplay");
            AssertAddressable(
                SceneGroupPath,
                "7805f495e3e548359589687ad0aed87d",
                "NavigationLoading");
            AssertAddressable(
                ContentGroupPath,
                "57f17675c8ca4383b42d4ce6c1159e4d",
                "MissionLevel1");
            AssertAddressable(
                ContentGroupPath,
                "53e08febe4d54897b832126da6a5b9e1",
                "PlayerCharacter");
            AssertAddressable(
                ContentGroupPath,
                "0406fc229dfd46a3923da136b5b6a9df",
                "EnergyOrb");
            AssertAddressable(
                ContentGroupPath,
                "f8b35415a9604c54addca8a9d6d4bf39",
                "PausePopup");
            AssertAddressable(
                ContentGroupPath,
                "c5b312f602fb41fa92b75adb73b6d7e9",
                "WinPopup");
            AssertAddressable(
                ContentGroupPath,
                "54f96a7df9371084591d4bdf273957dc",
                "LosePopup");
        }

        private static void AssertAddressable(
            string groupPath,
            string guid,
            string address)
        {
            Object group = AssetDatabase.LoadMainAssetAtPath(groupPath);
            Assert.That(group, Is.Not.Null);
            SerializedProperty entries = new SerializedObject(group)
                .FindProperty("m_SerializeEntries");
            Assert.That(entries, Is.Not.Null);

            for (int index = 0; index < entries.arraySize; index++)
            {
                SerializedProperty entry =
                    entries.GetArrayElementAtIndex(index);
                if (entry.FindPropertyRelative("m_GUID").stringValue != guid)
                {
                    continue;
                }

                Assert.That(
                    entry.FindPropertyRelative("m_Address").stringValue,
                    Is.EqualTo(address));
                return;
            }

            Assert.Fail($"Addressable GUID '{guid}' is not registered.");
        }

        private static T FindSingle<T>(UnityScene scene)
            where T : Component
        {
            T[] components = FindAll<T>(scene);
            Assert.That(
                components,
                Has.Length.EqualTo(1),
                $"Gameplay scene must contain exactly one {typeof(T).Name}.");
            return components[0];
        }

        private static T[] FindAll<T>(UnityScene scene)
            where T : Component
        {
            return scene
                .GetRootGameObjects()
                .SelectMany(root =>
                    root.GetComponentsInChildren<T>(true))
                .ToArray();
        }

        private static GameObject LoadPrefab(string path)
        {
            GameObject prefab =
                AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.That(prefab, Is.Not.Null, $"Missing prefab at {path}.");
            return prefab;
        }
    }
}
