using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using Game.Gameplay;
using Game.Mission;
using Game.Loading;
using Game.Menu;
using Game.Persistent.ApplicationUi.InAppNotifications;
using NUnit.Framework;
using UnityArchitect.Systems.LevelFlow;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Platforms.Unity.Pooling;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Time;

namespace Game.Tests.Mission
{
    [TestFixture]
    [Category("Integration")]
    public sealed class MissionEntryPlayModeTests
    {
        private const string BootstrapSceneName = "Bootstrap";
        private const float OperationTimeoutSeconds = 90f;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (!Application.isPlaying)
            {
                yield break;
            }

            UnityApplicationBootstrap bootstrap = FindLoadedBootstrap();
            if (bootstrap != null && bootstrap.Application != null)
            {
                Task shutdownTask = bootstrap.ShutdownAsync().AsTask();
                yield return WaitForTask(
                    shutdownTask,
                    "application shutdown during Gameplay cleanup");
                shutdownTask.GetAwaiter().GetResult();
            }

            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator Level_MenuPlayOwnsTheAttemptAndReleasesItOnReturn()
        {
            yield return new EnterPlayMode();
            UnityApplicationBootstrap bootstrap = FindLoadedBootstrap();
            if (bootstrap == null)
            {
                AsyncOperation load = SceneManager.LoadSceneAsync(BootstrapSceneName, LoadSceneMode.Single);
                Assert.That(load, Is.Not.Null);
                yield return load;
                bootstrap = FindRequiredLoadedBootstrap();
            }

            Task startup = bootstrap.WaitForStartupAsync().AsTask();
            yield return WaitForTask(startup, "level template startup");
            startup.GetAwaiter().GetResult();
            IServiceProvider services = bootstrap.Application.Services;
            SelectMissionMode(services);
            var navigator = services.GetRequiredService<IApplicationRouteNavigator>();
            var config = services.GetRequiredService<GameplayConfig>();
            var resources = services.GetRequiredService<IUnityResourceDiagnostics>();
            int residentInstances = resources.ActiveInstanceCount;

            MenuView menu = FindSingleLoaded<MenuView>(true);
            ClickThroughEventSystem(FindSingleLoaded<EventSystem>(false),
                RequireButton(menu.transform, "VisualRoot/Content/Center/StartButton"));

            float deadline = Time.realtimeSinceStartup + OperationTimeoutSeconds;
            while ((!ReferenceEquals(navigator.CurrentRoute, config.Route) || navigator.IsNavigating)
                && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(navigator.CurrentRoute, Is.SameAs(config.Route));
            Assert.That(resources.ActiveInstanceCount, Is.GreaterThan(residentInstances),
                "The level and player instances belong to the route while it is open.");
            Assert.That(services.GetRequiredService<IGameplayLevels>().State,
                Is.EqualTo(LevelFlowState.Playing));

            Task exit = navigator.NavigateAsync(config.ResolveReturnRoute(services.GetRequiredService<ApplicationRoutingConfig>())).AsTask();
            yield return WaitForTask(exit, "level template return to menu");
            exit.GetAwaiter().GetResult();
            Assert.That(resources.ActiveInstanceCount,
                Is.EqualTo(residentInstances + services.GetRequiredService<IUnityGameObjectPoolService>().InstanceCount),
                "Only inactive application-owned pooled orbs may remain after leaving Gameplay.");
            Assert.That(navigator.CurrentRoute, Is.SameAs(config.ResolveReturnRoute(services.GetRequiredService<ApplicationRoutingConfig>())));
            Assert.That(services.GetRequiredService<IGameplayLevels>().State, Is.EqualTo(LevelFlowState.Idle));
        }

        [UnityTest]
        public IEnumerator PointerRoundTrip_WhenApplicationRuns_PreservesOwnership()
        {
            yield return new EnterPlayMode();

            UnityApplicationBootstrap bootstrap = FindLoadedBootstrap();
            if (bootstrap == null)
            {
                AsyncOperation loadOperation = SceneManager.LoadSceneAsync(
                    BootstrapSceneName,
                    LoadSceneMode.Single);
                Assert.That(loadOperation, Is.Not.Null);
                yield return loadOperation;
                bootstrap = FindRequiredLoadedBootstrap();
            }

            Task startupTask = bootstrap.WaitForStartupAsync().AsTask();
            yield return WaitForTask(startupTask, "application startup");
            startupTask.GetAwaiter().GetResult();

            EventSystem eventSystem = FindSingleLoaded<EventSystem>(false);
            IServiceProvider services = bootstrap.Application.Services;
            SelectMissionMode(services);
            IInputService input =
                services.GetRequiredService<IInputService>();
            IApplicationRouteNavigator routeNavigator =
                services.GetRequiredService<IApplicationRouteNavigator>();
            ITransitionService transitions =
                services.GetRequiredService<ITransitionService>();
            ILocalizationService localization =
                services.GetRequiredService<ILocalizationService>();
            IUnityResourceDiagnostics resources =
                services.GetRequiredService<IUnityResourceDiagnostics>();
            MissionContentLoader content = services.GetRequiredService<MissionContentLoader>();
            Assert.That(content.IsLoaded, Is.False, "Gameplay content is not loaded at boot.");

            MenuView menuView = FindSingleLoaded<MenuView>(true);
            Button startButton = RequireButton(
                menuView.transform,
                "VisualRoot/Content/Center/StartButton");

            Assert.That(input.GetMap("Menu").IsEnabled, Is.True);
            Assert.That(input.GetMap("Gameplay").IsEnabled, Is.False);
            Assert.That(resources.ActiveInstanceCount, Is.Zero);
            // UI feedback sounds stay resident for the Persistent lifetime (Audio SFX bank); routes must not
            // add handles beyond them, and shutdown releases them all.
            int residentAssetHandles = resources.ActiveAssetHandleCount;
            Assert.That(residentAssetHandles, Is.GreaterThan(0));

            ClickThroughEventSystem(eventSystem, startButton);
            yield return WaitForFlowState(
                routeNavigator,
                input,
                "gameplay",
                "Gameplay",
                "Menu",
                "Gameplay",
                "Menu",
                transitions);

            GameplayView gameplayView =
                FindSingleLoaded<GameplayView>(true);
            MissionModeConfig missionConfig = content.Require<MissionModeConfig>();
            Assert.That(
                SceneManager.GetActiveScene().name,
                Is.EqualTo("Gameplay"));
            Assert.That(
                FindSingleLoaded<EventSystem>(false),
                Is.SameAs(eventSystem));
            Assert.That(input.GetMap("Menu").IsEnabled, Is.False);
            Assert.That(input.GetMap("Gameplay").IsEnabled, Is.True);
            Assert.That(content.IsLoaded, Is.True, "Gameplay content loads with the gameplay route.");
            Assert.That(resources.ActiveAssetHandleCount, Is.EqualTo(residentAssetHandles + 2),
                "The route adds two asset handles: gameplay content and the playing level it keeps for a retry.");
            // Level, player and the route's one HUD, plus the orbs.
            Assert.That(
                resources.ActiveInstanceCount,
                Is.EqualTo(
                    3 + missionConfig.MissionConfig.ActiveOrbCount));
            Assert.That(
                SceneManager.GetSceneByName("NavigationLoading").isLoaded,
                Is.False);

            Transform missionHud = FindSingleLoaded<MissionHudView>(true).transform;
            Assert.That(missionHud.IsChildOf(gameplayView.transform), Is.True, "The mission HUD lives in the screen.");
            Button returnButton = RequireButton(
                missionHud,
                "ReturnToMenuButton");
            Assert.That(
                ReadText(returnButton.transform),
                Is.EqualTo(localization.Get("ui.gameplay.back")));
            UnityLocalizedText levelText = FindLoaded<
                    UnityLocalizedText>(true)
                .Find(value => value.LocalizationKey ==
                               "ui.gameplay.level.sample");
            Assert.That(levelText, Is.Not.Null);
            Assert.That(
                ReadText(levelText.transform),
                Is.EqualTo(localization.Get("ui.gameplay.level.sample")));

            Button pauseButton = RequireButton(
                missionHud,
                "PauseButton");
            for (int iteration = 0; iteration < 2; iteration++)
            {
                ClickThroughEventSystem(eventSystem, pauseButton);
                yield return WaitForLoadedCount<PausePopupView>(
                    1,
                    true,
                    "gameplay pause popup");
                PausePopupView pauseView =
                    FindSingleLoaded<PausePopupView>(true);
                Button resumeButton = RequireButton(
                    pauseView.transform,
                    "VisualRoot/ResumeButton",
                    false);
                yield return WaitForInteractable(
                    resumeButton,
                    "gameplay pause resume button");
                Assert.That(resumeButton.IsInteractable(), Is.True);
                ClickThroughEventSystem(eventSystem, resumeButton);
                float dismissDeadline = Time.realtimeSinceStartup + OperationTimeoutSeconds;
                Transform pauseVisual = pauseView.transform.Find("VisualRoot");
                Assert.That(pauseVisual, Is.Not.Null);
                while (pauseVisual.gameObject.activeInHierarchy && Time.realtimeSinceStartup < dismissDeadline)
                {
                    yield return null;
                }

                Assert.That(pauseVisual.gameObject.activeInHierarchy, Is.False,
                    "Dismiss must hide the KeepAlive popup while retaining its cached instance.");
                Assert.That(services.GetRequiredService<IGameClock>().IsPaused, Is.False);
            }

            IInAppNotificationService notifications =
                services.GetRequiredService<ISharedServiceProvider>()
                    .GetRequiredService<IInAppNotificationService>();
            InAppNotificationId[] bannerIds =
            {
                new InAppNotificationId("test.banner.warning"),
                new InAppNotificationId("test.banner.error"),
            };
            InAppNotificationId[] toastIds =
            {
                new InAppNotificationId("test.toast.first"),
                new InAppNotificationId("test.toast.second"),
                new InAppNotificationId("test.toast.third"),
            };
            notifications.Show(
                Notification(
                    bannerIds[0],
                    InAppNotificationSeverity.Warning,
                    InAppNotificationLifetime.UntilDismissed));
            notifications.Show(
                Notification(
                    bannerIds[1],
                    InAppNotificationSeverity.Error,
                    InAppNotificationLifetime.UntilDismissed));
            for (int index = 0; index < toastIds.Length; index++)
            {
                notifications.Show(
                    Notification(
                        toastIds[index],
                        InAppNotificationSeverity.Info,
                        InAppNotificationLifetime.Transient));
            }

            yield return WaitForNotificationSurfaceCount(
                "BannerLayer",
                2);
            yield return WaitForNotificationSurfaceCount(
                "ToastLayer",
                3);
            Assert.That(
                FindLoaded<InAppNotificationMotion>(true)
                    .Exists(motion => motion.IsAnimating),
                Is.True);

            for (int index = 0; index < bannerIds.Length; index++)
            {
                Assert.That(notifications.Dismiss(bannerIds[index]), Is.True);
            }

            for (int index = 0; index < toastIds.Length; index++)
            {
                Assert.That(notifications.Dismiss(toastIds[index]), Is.True);
            }

            missionConfig.MissionSnapshotChannel.Raise(
                new MissionSnapshot(
                    missionConfig.MissionConfig.TargetEnergy,
                    missionConfig.MissionConfig.TargetEnergy,
                    7f,
                    false,
                    true,
                    true));
            yield return WaitForLoadedCount<WinPopupView>(
                1,
                true,
                "gameplay result popup");
            WinPopupView resultView =
                FindSingleLoaded<WinPopupView>(true);
            Button resultReturnButton = RequireButton(
                resultView.transform,
                "VisualRoot/ReturnToMenuButton",
                false);
            yield return WaitForInteractable(
                resultReturnButton,
                "gameplay result return-to-menu button");
            Transform resultTitle =
                resultView.transform.Find("VisualRoot/ResultTitleText");
            Assert.That(resultTitle, Is.Not.Null);
            Assert.That(
                ReadText(resultTitle),
                Is.EqualTo(localization.Get("ui.gameplay.result.success")));

            ClickThroughEventSystem(eventSystem, resultReturnButton);
            yield return WaitForFlowState(
                routeNavigator,
                input,
                "menu",
                "Menu",
                "Gameplay",
                "Menu",
                "Gameplay",
                transitions);

            Assert.That(
                SceneManager.GetActiveScene().name,
                Is.EqualTo("Menu"));
            Assert.That(FindLoaded<GameplayView>(false), Is.Empty);
            Assert.That(
                FindSingleLoaded<EventSystem>(false),
                Is.SameAs(eventSystem));
            Assert.That(input.GetMap("Menu").IsEnabled, Is.True);
            Assert.That(input.GetMap("Gameplay").IsEnabled, Is.False);
            Assert.That(resources.ActiveAssetHandleCount, Is.EqualTo(residentAssetHandles));
            Assert.That(content.IsLoaded, Is.False, "Gameplay content is released with the gameplay route.");
            IUnityGameObjectPoolService pool =
                services.GetRequiredService<IUnityGameObjectPoolService>();
            Assert.That(FindLoaded<EnergyOrbView>(true), Is.Empty);
            Assert.That(pool.InstanceCount, Is.EqualTo(missionConfig.MissionConfig.ActiveOrbCount));
            Assert.That(resources.ActiveInstanceCount, Is.EqualTo(pool.InstanceCount),
                "Only inactive application-owned pooled orbs may remain after leaving Gameplay.");
            Assert.That(
                SceneManager.GetSceneByName("NavigationLoading").isLoaded,
                Is.False);

            Task shutdownTask = bootstrap.ShutdownAsync().AsTask();
            yield return WaitForTask(shutdownTask, "application shutdown");
            shutdownTask.GetAwaiter().GetResult();
            Assert.That(bootstrap.Application, Is.Null);
            Assert.That(pool.InstanceCount, Is.Zero);
            Assert.That(resources.ActiveAssetHandleCount, Is.Zero);
            Assert.That(resources.ActiveInstanceCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator Shutdown_WhenGameplayIsActive_ReleasesOwnedContent()
        {
            return ShutdownGameplay(false, false);
        }

        [UnityTest]
        public IEnumerator Shutdown_WhenGameplayIsPaused_ReleasesOwnedContent()
        {
            return ShutdownGameplay(true, false);
        }

        [UnityTest]
        public IEnumerator Shutdown_WhenLeavingGameplay_CleansInFlightNavigation()
        {
            return ShutdownGameplay(false, true);
        }

        private static IEnumerator ShutdownGameplay(bool pause, bool duringNavigation)
        {
            yield return new EnterPlayMode();
            UnityApplicationBootstrap bootstrap = FindLoadedBootstrap();
            if (bootstrap == null)
            {
                AsyncOperation load = SceneManager.LoadSceneAsync(BootstrapSceneName, LoadSceneMode.Single);
                Assert.That(load, Is.Not.Null);
                yield return load;
                bootstrap = FindRequiredLoadedBootstrap();
            }

            Task startup = bootstrap.WaitForStartupAsync().AsTask();
            yield return WaitForTask(startup, "shutdown fixture startup");
            startup.GetAwaiter().GetResult();
            IServiceProvider services = bootstrap.Application.Services;
            SelectMissionMode(services);
            IApplicationRouteNavigator navigator = services.GetRequiredService<IApplicationRouteNavigator>();
            GameplayConfig config = services.GetRequiredService<GameplayConfig>();
            IUnityGameObjectPoolService pool = services.GetRequiredService<IUnityGameObjectPoolService>();
            IUnityResourceDiagnostics resources = services.GetRequiredService<IUnityResourceDiagnostics>();
            Task enter = navigator.NavigateAsync(config.Route).AsTask();
            yield return WaitForTask(enter, "enter Gameplay before shutdown");
            enter.GetAwaiter().GetResult();
            Assert.That(navigator.CurrentRoute, Is.SameAs(config.Route));
            MissionSessionFactory sessions = services.GetRequiredService<MissionContentLoader>()
                .Require<MissionSessionFactory>();
            Assert.That(resources.ActiveInstanceCount, Is.GreaterThanOrEqualTo(2));
            Assert.That(pool.InstanceCount, Is.GreaterThan(0));

            if (pause)
            {
                MissionHudView hud = FindSingleLoaded<MissionHudView>(true);
                Button button = RequireButton(hud.transform, "PauseButton");
                ClickThroughEventSystem(FindSingleLoaded<EventSystem>(false), button);
                yield return WaitForLoadedCount<PausePopupView>(1, true, "pause before shutdown");
                Assert.That(services.GetRequiredService<IGameClock>().IsPaused, Is.True);
            }

            Task navigation = null;
            if (duringNavigation)
            {
                navigation = navigator.NavigateAsync(config.ResolveReturnRoute(services.GetRequiredService<ApplicationRoutingConfig>())).AsTask();
                Assert.That(navigator.IsNavigating, Is.True, "The test must interrupt a live navigation.");
            }

            Task shutdown = bootstrap.ShutdownAsync().AsTask();
            yield return WaitForTask(shutdown, "shutdown with owned Gameplay content");
            shutdown.GetAwaiter().GetResult();
            if (navigation != null)
            {
                yield return WaitForTask(navigation, "navigation interrupted by shutdown");
                try
                {
                    navigation.GetAwaiter().GetResult();
                }
                catch (OperationCanceledException)
                {
                    // UniTask.AsTask can surface cancellation as a faulted Task.
                    // Shutdown intentionally cancels this in-flight navigation.
                }
            }

            Assert.That(bootstrap.Application, Is.Null);
            Assert.That(sessions.TryGetSnapshot(out _), Is.False);
            Assert.That(pool.InstanceCount, Is.Zero);
            Assert.That(resources.ActiveAssetHandleCount, Is.Zero);
            Assert.That(resources.ActiveInstanceCount, Is.Zero);
            Assert.That(FindLoaded<GameplayView>(false), Is.Empty);
            Assert.That(FindLoaded<PausePopupView>(false), Is.Empty);
            Assert.That(SceneManager.GetSceneByName("Gameplay").isLoaded, Is.False);
            Assert.That(SceneManager.GetSceneByName("NavigationLoading").isLoaded, Is.False);
        }

        private static Button RequireButton(
            Transform root,
            string path,
            bool requireInteractable = true)
        {
            Transform target = root.Find(path);
            Assert.That(target, Is.Not.Null, $"Missing button path '{path}'.");
            Button button = target.GetComponent<Button>();
            Assert.That(button, Is.Not.Null, $"'{path}' has no Unity Button.");
            if (requireInteractable)
            {
                Assert.That(button.IsInteractable(), Is.True);
            }

            return button;
        }

        private static string ReadText(Transform root)
        {
            MonoBehaviour[] behaviours =
                root.GetComponentsInChildren<MonoBehaviour>(true);
            for (int index = 0; index < behaviours.Length; index++)
            {
                MonoBehaviour behaviour = behaviours[index];
                if (behaviour != null &&
                    behaviour.GetType().FullName ==
                    "TMPro.TextMeshProUGUI")
                {
                    return behaviour.GetType().GetProperty("text")
                        ?.GetValue(behaviour) as string;
                }
            }

            Assert.Fail($"'{root.name}' contains no TMP text.");
            return null;
        }

        private static InAppNotificationRequest Notification(
            InAppNotificationId id,
            InAppNotificationSeverity severity,
            InAppNotificationLifetime lifetime)
        {
            return new InAppNotificationRequest(
                id,
                "ui.system.network.no_connection",
                severity,
                lifetime);
        }

        private static void ClickThroughEventSystem(
            EventSystem eventSystem,
            Button button)
        {
            Canvas.ForceUpdateCanvases();
            RectTransform rect = button.transform as RectTransform;
            Assert.That(rect, Is.Not.Null);
            Canvas canvas = button.GetComponentInParent<Canvas>();
            Assert.That(canvas, Is.Not.Null);
            Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null
                : canvas.worldCamera;
            Vector2 position = RectTransformUtility.WorldToScreenPoint(
                camera,
                rect.TransformPoint(rect.rect.center));
            PointerEventData pointer = new PointerEventData(eventSystem)
            {
                button = PointerEventData.InputButton.Left,
                eligibleForClick = true,
                position = position,
                pressPosition = position
            };
            List<RaycastResult> results = new List<RaycastResult>();
            eventSystem.RaycastAll(pointer, results);

            RaycastResult hit = default;
            bool found = false;
            for (int index = 0; index < results.Count; index++)
            {
                Transform result = results[index].gameObject.transform;
                if (result != button.transform &&
                    !result.IsChildOf(button.transform))
                {
                    continue;
                }

                hit = results[index];
                found = true;
                break;
            }

            Assert.That(
                found,
                Is.True,
                $"EventSystem did not raycast button '{button.name}'.");
            pointer.pointerCurrentRaycast = hit;
            pointer.pointerPressRaycast = hit;
            pointer.pointerEnter = hit.gameObject;
            ExecuteEvents.ExecuteHierarchy(
                hit.gameObject,
                pointer,
                ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(
                hit.gameObject,
                pointer,
                ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(
                hit.gameObject,
                pointer,
                ExecuteEvents.pointerClickHandler);
        }

        private static IEnumerator WaitForFlowState(
            IApplicationRouteNavigator routeNavigator,
            IInputService input,
            string routeId,
            string activeSceneName,
            string unloadedSceneName,
            string enabledMapName,
            string disabledMapName,
            ITransitionService transitions)
        {
            float deadline =
                Time.realtimeSinceStartup + OperationTimeoutSeconds;
            while ((!IsFlowSettled(
                        routeNavigator,
                        input,
                        routeId,
                        activeSceneName,
                        unloadedSceneName,
                        enabledMapName,
                        disabledMapName)) &&
                   Time.realtimeSinceStartup < deadline)
            {
                AssertNoUncoveredOwnerOverlap(transitions);
                yield return null;
            }

            AssertNoUncoveredOwnerOverlap(transitions);

            Assert.That(
                IsFlowSettled(
                    routeNavigator,
                    input,
                    routeId,
                    activeSceneName,
                    unloadedSceneName,
                    enabledMapName,
                    disabledMapName),
                Is.True,
                $"Timed out waiting for scene '{activeSceneName}' to settle.");
        }

        private static IEnumerator WaitForLoadedCount<T>(
            int expectedCount,
            bool activeOnly,
            string operationName)
            where T : Component
        {
            float deadline =
                Time.realtimeSinceStartup + OperationTimeoutSeconds;
            while (FindLoaded<T>(activeOnly).Count != expectedCount &&
                   Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(
                FindLoaded<T>(activeOnly),
                Has.Count.EqualTo(expectedCount),
                $"Timed out waiting for {operationName}.");
        }

        private static IEnumerator WaitForInteractable(
            Button button,
            string operationName)
        {
            float deadline =
                Time.realtimeSinceStartup + OperationTimeoutSeconds;
            // A popup in its enter transition keeps its controls interactable but stops taps until it ends.
            while (!(button.IsInteractable() && ReceivesTaps(button)) &&
                   Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(
                button.IsInteractable() && ReceivesTaps(button),
                Is.True,
                $"Timed out waiting for {operationName}.");
        }

        private static bool ReceivesTaps(Button button)
        {
            for (Transform current = button.transform; current != null; current = current.parent)
            {
                CanvasGroup group = current.GetComponent<CanvasGroup>();
                if (group == null)
                {
                    continue;
                }

                if (!group.blocksRaycasts)
                {
                    return false;
                }

                if (group.ignoreParentGroups)
                {
                    return true;
                }
            }

            return true;
        }

        private static IEnumerator WaitForNotificationSurfaceCount(
            string containerName,
            int expectedCount)
        {
            float deadline =
                Time.realtimeSinceStartup + OperationTimeoutSeconds;
            while (CountActiveNotifications(containerName) != expectedCount &&
                   Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(
                CountActiveNotifications(containerName),
                Is.EqualTo(expectedCount),
                $"Timed out waiting for {expectedCount} active notification " +
                $"views in '{containerName}'.");
        }

        private static int CountActiveNotifications(string containerName)
        {
            List<InAppNotificationView> views =
                FindLoaded<InAppNotificationView>(true);
            int count = 0;
            for (int index = 0; index < views.Count; index++)
            {
                Transform parent = views[index].transform.parent;
                if (parent != null && parent.name == containerName)
                {
                    count++;
                }
            }

            return count;
        }

        private static void AssertNoUncoveredOwnerOverlap(
            ITransitionService transitions)
        {
            bool menuVisible = FindLoaded<MenuView>(true).Count > 0;
            bool gameplayVisible = FindLoaded<GameplayView>(true).Count > 0;
            bool loadingVisible = FindLoaded<LoadingView>(true)
                .Exists(value => value.IsVisible);

            if (menuVisible && gameplayVisible)
            {
                Assert.That(
                    transitions.IsCovered || loadingVisible,
                    Is.True,
                    "Menu and Gameplay were simultaneously visible without " +
                    "a valid transition/loading visual owner.");
            }
        }

        private static bool IsFlowSettled(
            IApplicationRouteNavigator routeNavigator,
            IInputService input,
            string routeId,
            string activeSceneName,
            string unloadedSceneName,
            string enabledMapName,
            string disabledMapName)
        {
            return routeNavigator.CurrentRoute != null &&
                   routeNavigator.CurrentRoute.Id == routeId &&
                   SceneManager.GetActiveScene().name == activeSceneName &&
                   !SceneManager.GetSceneByName(
                       "NavigationLoading").isLoaded &&
                   !SceneManager.GetSceneByName(unloadedSceneName).isLoaded &&
                   input.GetMap(enabledMapName).IsEnabled &&
                   !input.GetMap(disabledMapName).IsEnabled;
        }

        // These tests exercise the shipped Mission sample; a game that lists other modes first still runs them on
        // Mission, and one without Mission skips them.
        private static void SelectMissionMode(IServiceProvider services)
        {
            LevelModeCatalog catalog = services.GetRequiredService<GameplayConfig>().ModeCatalog;
            LevelModeDefinition mission = catalog?.Modes.FirstOrDefault(mode => mode != null && mode.Mode is MissionMode);
            if (catalog != null && mission == null)
            {
                Assert.Ignore("The game ships no Mission mode.");
            }

            if (mission != null)
            {
                services.GetRequiredService<IGameplayModeSelector>().Select(mission.ModeId);
            }
        }

        private static IEnumerator WaitForTask(
            Task task,
            string operationName)
        {
            Assert.That(task, Is.Not.Null);
            float deadline =
                Time.realtimeSinceStartup + OperationTimeoutSeconds;
            while (!task.IsCompleted && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(
                task.IsCompleted,
                Is.True,
                $"Timed out while waiting for {operationName}.");
        }

        private static T FindSingleLoaded<T>(bool activeOnly)
            where T : Component
        {
            IReadOnlyList<T> candidates = FindLoaded<T>(activeOnly);
            Assert.That(
                candidates,
                Has.Count.EqualTo(1),
                $"Expected exactly one loaded {typeof(T).Name}.");
            return candidates[0];
        }

        private static List<T> FindLoaded<T>(bool activeOnly)
            where T : Component
        {
            T[] candidates = Resources.FindObjectsOfTypeAll<T>();
            List<T> loaded = new List<T>();
            for (int index = 0; index < candidates.Length; index++)
            {
                T candidate = candidates[index];
                if (candidate == null ||
                    !candidate.gameObject.scene.IsValid() ||
                    !candidate.gameObject.scene.isLoaded ||
                    (activeOnly && !candidate.gameObject.activeInHierarchy))
                {
                    continue;
                }

                loaded.Add(candidate);
            }

            return loaded;
        }

        private static UnityApplicationBootstrap
            FindRequiredLoadedBootstrap()
        {
            UnityApplicationBootstrap bootstrap = FindLoadedBootstrap();
            Assert.That(bootstrap, Is.Not.Null);
            return bootstrap;
        }

        private static UnityApplicationBootstrap FindLoadedBootstrap()
        {
            UnityApplicationBootstrap[] candidates =
                Resources.FindObjectsOfTypeAll<UnityApplicationBootstrap>();
            UnityApplicationBootstrap result = null;
            for (int index = 0; index < candidates.Length; index++)
            {
                UnityApplicationBootstrap candidate = candidates[index];
                if (candidate == null ||
                    !candidate.gameObject.scene.IsValid() ||
                    !candidate.gameObject.scene.isLoaded)
                {
                    continue;
                }

                Assert.That(result, Is.Null);
                result = candidate;
            }

            return result;
        }
    }
}
