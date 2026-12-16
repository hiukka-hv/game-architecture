using System.Collections.Generic;
using System.Linq;
using Game.Persistent.ApplicationUi;
using Game.Persistent.ApplicationUi.Connectivity;
using Game.Persistent.ApplicationUi.InAppNotifications;
using Game.Persistent.Analytics.Consent;
using Game.Persistent.Network;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Platforms.Unity.Presentation;
using UnityArchitect.Platforms.Unity.Presentation.MVP;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Platforms.Unity.UGUI.Presentation;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace Game.Tests.Persistent.ApplicationUi
{
    public sealed class ApplicationUiCompositionTests
    {
        private const string ApplicationUiPrefabPath =
            "Assets/Game/Shell/Persistent/Prefabs/ApplicationUi/ApplicationUi.prefab";

        private const string BannerPrefabPath =
            "Assets/Game/Shell/Persistent/Prefabs/ApplicationUi/" +
            "InAppNotifications/InAppNotificationBanner.prefab";

        private const string ToastPrefabPath =
            "Assets/Game/Shell/Persistent/Prefabs/ApplicationUi/" +
            "InAppNotifications/InAppNotificationToast.prefab";

        private const string ConnectivityPopupPrefabPath =
            "Assets/Game/Shell/Persistent/Prefabs/ApplicationUi/" +
            "Connectivity/ConnectivityRequirementPopup.prefab";

        private const string AnalyticsConsentPopupPrefabPath =
            "Assets/Game/Shell/Persistent/Prefabs/ApplicationUi/" +
            "Analytics/AnalyticsConsentPopup.prefab";

        private const string PersistentScenePath =
            "Assets/Game/Shell/Persistent/Scenes/Persistent.unity";

        private const string LocalizationConfigPath =
            "Assets/Game/Shell/Persistent/Configs/Services/Localization/" +
            "LocalizationConfig.asset";

        [Test]
        public void ApplicationUiPrefab_WhenImported_HasOwnedScopeAndSurfaces()
        {
            GameObject prefab = LoadPrefab(ApplicationUiPrefabPath);

            Assert.That(
                prefab.GetComponentsInChildren<UnityUIScope>(true),
                Has.Length.EqualTo(1));
            Assert.That(
                prefab.GetComponentsInChildren<UnityLocalizationScope>(true),
                Has.Length.EqualTo(1));
            Assert.That(
                prefab.GetComponentsInChildren<ViewRoot>(true),
                Has.Length.EqualTo(1));
            Assert.That(
                prefab.GetComponentsInChildren<UnityMvpUiScopeParticipant>(true),
                Has.Length.EqualTo(1));
            Assert.That(
                prefab.GetComponentsInChildren<InAppNotificationView>(true),
                Has.Length.EqualTo(2));
            Assert.That(
                prefab.GetComponentsInChildren<InAppNotificationMotion>(true),
                Has.Length.EqualTo(2));
            Assert.That(
                prefab.GetComponentsInChildren<VerticalLayoutGroup>(true),
                Has.Length.EqualTo(3));
            Assert.That(
                prefab.GetComponentsInChildren<InAppNotificationView>(true)
                    .All(view => !view.gameObject.activeSelf),
                Is.True);
            Assert.That(
                prefab.GetComponentsInChildren<UnityLocalizedText>(true),
                Has.Length.EqualTo(9));
            Assert.That(
                prefab.GetComponentsInChildren<
                    ConnectivityRequirementView>(true),
                Has.Length.EqualTo(1));
            Assert.That(
                prefab.GetComponentsInChildren<
                    ConnectivityRequirementPresenterBinder>(true),
                Has.Length.EqualTo(1));
            Assert.That(
                prefab.GetComponentsInChildren<AnalyticsConsentView>(true),
                Has.Length.EqualTo(1));
            Assert.That(
                prefab.GetComponentsInChildren<
                    AnalyticsConsentPresenterBinder>(true),
                Has.Length.EqualTo(1));
            Assert.That(
                prefab.GetComponentsInChildren<EventSystem>(true),
                Is.Empty);

            Assert.That(
                prefab.GetComponentsInChildren<UnitySceneServiceInstaller>(true),
                Is.Empty,
                "The mounted application UI keeps its installer in the Persistent scene.");

            Canvas canvas = prefab.GetComponentInChildren<Canvas>(true);
            Assert.That(canvas.sortingOrder, Is.EqualTo(500));
            Assert.That(
                canvas.GetComponent<CanvasScaler>(),
                Is.Not.Null);
            Assert.That(
                canvas.GetComponent<UGuiAdaptiveCanvasScaler>(),
                Is.Not.Null);
            Assert.That(
                prefab.GetComponentInChildren<UGuiSafeAreaFitter>(true),
                Is.Not.Null);

            Transform stack = prefab.transform
                .Find("ApplicationUiCanvas/SafeArea/NotificationStack");
            Assert.That(stack, Is.Not.Null);
            Assert.That(stack.GetChild(0).name, Is.EqualTo("BannerLayer"));
            Assert.That(stack.GetChild(1).name, Is.EqualTo("ToastLayer"));
            VerticalLayoutGroup stackLayout =
                stack.GetComponent<VerticalLayoutGroup>();
            Assert.That(
                stackLayout.childAlignment,
                Is.EqualTo(TextAnchor.UpperCenter));
            Assert.That(stackLayout.spacing, Is.GreaterThan(0f));

            InAppNotificationMotion[] motions =
                prefab.GetComponentsInChildren<InAppNotificationMotion>(true);
            Assert.That(
                motions.OfType<InAppNotificationBannerMotion>().Count(),
                Is.EqualTo(1));
            Assert.That(
                motions.OfType<InAppNotificationToastMotion>().Count(),
                Is.EqualTo(1));
            Assert.That(motions.All(UsesChildMotionTarget), Is.True);

            Transform popup = prefab.transform.Find(
                "ApplicationUiCanvas/ConnectivityRequirementPopup");
            Assert.That(popup, Is.Not.Null);
            Assert.That(popup.gameObject.activeSelf, Is.False);

            Transform analyticsConsentPopup = prefab.transform.Find(
                "ApplicationUiCanvas/AnalyticsConsentPopup");
            Assert.That(analyticsConsentPopup, Is.Not.Null);
            Assert.That(
                analyticsConsentPopup.gameObject.activeSelf,
                Is.False);
        }

        [Test]
        public void ConnectivityRequirementPopup_WhenImported_UsesSharedUiPrefabs()
        {
            GameObject prefab = LoadPrefab(ConnectivityPopupPrefabPath);

            Assert.That(
                prefab.GetComponentsInChildren<
                    ConnectivityRequirementView>(true),
                Has.Length.EqualTo(1));
            Assert.That(
                prefab.GetComponentsInChildren<
                    UnityLocalizedText>(true),
                Has.Length.EqualTo(3));
            Assert.That(
                prefab.GetComponentsInChildren<
                    UGuiActionButtonView>(true),
                Has.Length.EqualTo(1));
            Assert.That(
                prefab.GetComponentsInChildren<
                    UGuiSafeAreaFitter>(true),
                Has.Length.EqualTo(1));
            Assert.That(prefab.activeSelf, Is.False);
            Assert.DoesNotThrow(
                prefab.GetComponent<ConnectivityRequirementView>()
                    .ValidateConfiguration);
        }

        [Test]
        public void AnalyticsConsentPopup_WhenImported_UsesSharedUiPrefabs()
        {
            GameObject prefab = LoadPrefab(AnalyticsConsentPopupPrefabPath);

            Assert.That(
                prefab.GetComponentsInChildren<AnalyticsConsentView>(true),
                Has.Length.EqualTo(1));
            Assert.That(
                prefab.GetComponentsInChildren<UnityLocalizedText>(true),
                Has.Length.EqualTo(4));
            Assert.That(
                prefab.GetComponentsInChildren<UGuiActionButtonView>(true),
                Has.Length.EqualTo(2));
            Assert.That(
                prefab.GetComponentsInChildren<UGuiSafeAreaFitter>(true),
                Has.Length.EqualTo(1));
            Assert.That(prefab.activeSelf, Is.False);
            Assert.DoesNotThrow(
                prefab.GetComponent<AnalyticsConsentView>()
                    .ValidateConfiguration);
        }

        [Test]
        public void AnalyticsConsentLocalization_WhenConfigured_CoversAllLocales()
        {
            Object config = AssetDatabase.LoadMainAssetAtPath(
                LocalizationConfigPath);
            Assert.That(config, Is.Not.Null);
            var serialized = new SerializedObject(config);
            SerializedProperty tables = serialized.FindProperty("tables");
            Assert.That(tables, Is.Not.Null);
            Assert.That(tables.arraySize, Is.GreaterThan(0));

            string[] keys =
            {
                "ui.analytics.consent.title",
                "ui.analytics.consent.message",
                "ui.analytics.consent.allow",
                "ui.analytics.consent.decline"
            };

            for (int tableIndex = 0;
                 tableIndex < tables.arraySize;
                 tableIndex++)
            {
                SerializedProperty table = tables
                    .GetArrayElementAtIndex(tableIndex);
                string locale = table.FindPropertyRelative("locale")
                    .stringValue;
                SerializedProperty entries = table
                    .FindPropertyRelative("entries");
                var localizedKeys = new HashSet<string>();

                for (int entryIndex = 0;
                     entryIndex < entries.arraySize;
                     entryIndex++)
                {
                    localizedKeys.Add(
                        entries.GetArrayElementAtIndex(entryIndex)
                            .FindPropertyRelative("key")
                            .stringValue);
                }

                Assert.That(
                    localizedKeys,
                    Is.SupersetOf(keys),
                    $"Locale '{locale}' is missing Analytics " +
                    "consent keys.");
            }
        }

        [TestCase(BannerPrefabPath)]
        [TestCase(ToastPrefabPath)]
        public void NotificationSurface_WhenImported_UsesLocalizedTextPrefab(
            string prefabPath)
        {
            GameObject prefab = LoadPrefab(prefabPath);

            Assert.That(
                prefab.GetComponentsInChildren<InAppNotificationView>(true),
                Has.Length.EqualTo(1));
            Assert.That(
                prefab.GetComponentsInChildren<InAppNotificationMotion>(true),
                Has.Length.EqualTo(1));
            InAppNotificationMotion motion =
                prefab.GetComponentInChildren<InAppNotificationMotion>(true);
            Assert.That(UsesChildMotionTarget(motion), Is.True);
            Assert.That(
                prefabPath == BannerPrefabPath
                    ? motion is InAppNotificationBannerMotion
                    : motion is InAppNotificationToastMotion,
                Is.True);
            Assert.That(
                prefab.GetComponent<InAppNotificationView>()
                    .gameObject.activeSelf,
                Is.False);
            Assert.That(
                prefab.GetComponentsInChildren<UnityLocalizedText>(true),
                Has.Length.EqualTo(1));
            Assert.That(
                prefab.GetComponentsInChildren<Graphic>(true)
                    .All(graphic => !graphic.raycastTarget),
                Is.True);
        }

        [Test]
        public void PersistentScene_WhenImported_OwnsOneApplicationUiAndEventSystem()
        {
            UnityScene scene =
                EditorSceneManager.OpenPreviewScene(PersistentScenePath);

            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                Assert.That(roots, Has.Length.EqualTo(1));
                GameObject persistentRoot = roots[0];
                Assert.That(
                    persistentRoot.name,
                    Is.EqualTo("PersistentSceneRoot"));
                Assert.That(
                    persistentRoot.GetComponent<UnitySceneRoot>(),
                    Is.Not.Null);
                Assert.That(
                    persistentRoot.GetComponent<
                        UnitySharedSceneServiceScope>(),
                    Is.Not.Null);

                Transform services =
                    persistentRoot.transform.Find("Services");
                Transform applicationUi =
                    persistentRoot.transform.Find("ApplicationUi");
                Assert.That(services, Is.Not.Null);
                Assert.That(applicationUi, Is.Not.Null);
                Assert.That(
                    services.GetComponent<UnitySceneServiceScope>(),
                    Is.Null);
                ApplicationUiMount mount = applicationUi.GetComponent<ApplicationUiMount>();
                Assert.That(mount, Is.Not.Null);
                ApplicationUiConfig config = new SerializedObject(mount)
                    .FindProperty("config").objectReferenceValue as ApplicationUiConfig;
                Assert.That(config, Is.Not.Null);
                Assert.That(config.Prefab, Is.EqualTo(LoadPrefab(ApplicationUiPrefabPath)));

                ApplicationUiServiceInstaller installer =
                    services.GetComponentInChildren<ApplicationUiServiceInstaller>(true);
                Assert.That(installer, Is.Not.Null);
                SerializedObject installerObject = new SerializedObject(installer);
                Assert.That(
                    installerObject.FindProperty("applicationUiMount").objectReferenceValue,
                    Is.EqualTo(mount));
                ConnectivityPresentationConfig connectivityConfig =
                    installerObject
                        .FindProperty("connectivityPresentationConfig")
                        .objectReferenceValue as ConnectivityPresentationConfig;
                Assert.That(connectivityConfig, Is.Not.Null);
                Assert.That(connectivityConfig.AccessPolicy, Is.Not.Null);
                Assert.DoesNotThrow(connectivityConfig.Validate);
                Assert.That(
                    installerObject.FindProperty("notificationConfig").objectReferenceValue,
                    Is.Not.Null);

                Assert.That(
                    roots.SelectMany(root =>
                            root.GetComponentsInChildren<
                                ApplicationUiServiceInstaller>(true))
                        .Count(),
                    Is.EqualTo(1));
                Assert.That(
                    roots.SelectMany(root =>
                            root.GetComponentsInChildren<EventSystem>(true))
                        .Count(),
                    Is.EqualTo(1));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static GameObject LoadPrefab(string path)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.That(prefab, Is.Not.Null, $"Missing prefab at '{path}'.");
            return prefab;
        }

        private static bool UsesChildMotionTarget(
            InAppNotificationMotion motion)
        {
            SerializedObject serialized = new SerializedObject(motion);
            RectTransform layoutTarget = serialized
                .FindProperty("layoutTarget")
                .objectReferenceValue as RectTransform;
            RectTransform motionTarget = serialized
                .FindProperty("motionTarget")
                .objectReferenceValue as RectTransform;
            return layoutTarget != null &&
                   motionTarget != null &&
                   layoutTarget != motionTarget &&
                   motionTarget.IsChildOf(layoutTarget);
        }
    }
}
