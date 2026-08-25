using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using Game.Gameplay;
using Game.Loading;
using Game.Menu;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Localization;

namespace Game.Tests.Gameplay
{
    [TestFixture]
    public sealed class GameplayEntryPlayModeTests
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
            GameplayConfig gameplayConfig =
                services.GetRequiredService<GameplayConfig>();

            MenuView menuView = FindSingleLoaded<MenuView>(true);
            Button startButton = RequireButton(
                menuView.transform,
                "VisualRoot/Content/StartButton");

            Assert.That(input.GetMap("Menu").IsEnabled, Is.True);
            Assert.That(input.GetMap("Gameplay").IsEnabled, Is.False);
            Assert.That(resources.ActiveInstanceCount, Is.Zero);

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
            Assert.That(
                SceneManager.GetActiveScene().name,
                Is.EqualTo("Gameplay"));
            Assert.That(
                FindSingleLoaded<EventSystem>(false),
                Is.SameAs(eventSystem));
            Assert.That(input.GetMap("Menu").IsEnabled, Is.False);
            Assert.That(input.GetMap("Gameplay").IsEnabled, Is.True);
            Assert.That(resources.ActiveAssetHandleCount, Is.Zero);
            Assert.That(
                resources.ActiveInstanceCount,
                Is.EqualTo(
                    2 + gameplayConfig.MissionConfig.ActiveOrbCount));
            Assert.That(
                SceneManager.GetSceneByName("NavigationLoading").isLoaded,
                Is.False);

            Button returnButton = RequireButton(
                gameplayView.transform,
                "VisualRoot/ReturnToMenuButton");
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
            ClickThroughEventSystem(eventSystem, returnButton);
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
            Assert.That(resources.ActiveAssetHandleCount, Is.Zero);
            Assert.That(resources.ActiveInstanceCount, Is.Zero);
            Assert.That(
                SceneManager.GetSceneByName("NavigationLoading").isLoaded,
                Is.False);

            Task shutdownTask = bootstrap.ShutdownAsync().AsTask();
            yield return WaitForTask(shutdownTask, "application shutdown");
            shutdownTask.GetAwaiter().GetResult();
            Assert.That(bootstrap.Application, Is.Null);
        }

        private static Button RequireButton(Transform root, string path)
        {
            Transform target = root.Find(path);
            Assert.That(target, Is.Not.Null, $"Missing button path '{path}'.");
            Button button = target.GetComponent<Button>();
            Assert.That(button, Is.Not.Null, $"'{path}' has no Unity Button.");
            Assert.That(button.IsInteractable(), Is.True);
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
