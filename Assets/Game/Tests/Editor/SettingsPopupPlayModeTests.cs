using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Menu;
using Game.Settings;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.UGUI.Presentation;
using UnityArchitect.Systems.Localization;

namespace Game.Tests
{
    [TestFixture]
    public sealed class SettingsPopupPlayModeTests
    {
        private const string BootstrapSceneName = "Bootstrap";
        private const float OperationTimeoutSeconds = 90f;
        private const float UiTimeoutSeconds = 10f;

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
                    "application shutdown during Settings cleanup");
                shutdownTask.GetAwaiter().GetResult();
            }

            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator PointerFlow_WhenApplicationRuns_UsesSharedInputAndKeepAlivePopup()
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
            Assert.That(eventSystem.gameObject.name, Is.EqualTo("PresentationService"));
            Assert.That(eventSystem.currentInputModule, Is.Not.Null);
            Assert.That(
                eventSystem.currentInputModule.GetType().FullName,
                Is.EqualTo(
                    "UnityEngine.InputSystem.UI.InputSystemUIInputModule"));

            ISharedServiceProvider sharedServices = bootstrap.Application
                .Services.GetRequiredService<ISharedServiceProvider>();
            ILocalizationService localization = sharedServices
                .GetRequiredService<ILocalizationService>();
            MenuView menuView = FindSingleLoaded<MenuView>(true);
            Button settingsButton = RequireButton(
                menuView.transform,
                "SettingsButton");
            UGuiActionButtonView settingsButtonView =
                RequireActionButtonView(settingsButton);

            ClickThroughEventSystem(eventSystem, settingsButton);
            Assert.That(settingsButtonView.IsBusy, Is.True);
            yield return WaitForActionButtonIdle(
                settingsButtonView,
                "opening Settings");
            yield return WaitForActiveSettingsView();

            SettingsView firstView = FindSingleLoaded<SettingsView>(true);
            GameObject firstPopup = firstView.transform.parent.gameObject;
            firstView.ValidateConfiguration();
            AssertLocalizedButton(
                firstView.transform,
                "Panel/Header/CloseButton",
                localization,
                "ui.settings.close");
            AssertLocalizedButton(
                firstView.transform,
                "Panel/Footer/ResetButton",
                localization,
                "ui.settings.reset");
            AssertLocalizedButton(
                firstView.transform,
                "Panel/Footer/SaveButton",
                localization,
                "ui.settings.save");

            GameSettings settings = sharedServices
                .GetRequiredService<GameSettings>();
            string initialLanguage = settings.LanguageCode;
            Transform languageTransform = firstView.transform.Find(
                "Panel/Content/PreferencesSection/LanguageRow/Dropdown");
            Assert.That(languageTransform, Is.Not.Null);
            UGuiDropdownView languageDropdown =
                languageTransform.GetComponent<UGuiDropdownView>();
            Assert.That(languageDropdown, Is.Not.Null);
            languageDropdown.ValidateConfiguration();
            Component nativeDropdown = languageTransform.GetComponent(
                "TMPro.TMP_Dropdown");
            Assert.That(nativeDropdown, Is.Not.Null);
            PropertyInfo optionsProperty = nativeDropdown.GetType()
                .GetProperty("options");
            PropertyInfo valueProperty = nativeDropdown.GetType()
                .GetProperty("value");
            Assert.That(optionsProperty, Is.Not.Null);
            Assert.That(valueProperty, Is.Not.Null);
            IList options = optionsProperty.GetValue(nativeDropdown) as IList;
            Assert.That(options, Has.Count.EqualTo(5));
            Assert.That(
                GetOptionText(options[0]),
                Is.EqualTo("English"));
            Assert.That(
                GetOptionText(options[1]),
                Is.EqualTo("Vietnamese"));
            SerializedObject dropdownSerialized =
                new SerializedObject(nativeDropdown);
            Graphic captionGraphic = dropdownSerialized
                .FindProperty("m_CaptionText")
                .objectReferenceValue as Graphic;
            RectTransform template = dropdownSerialized
                .FindProperty("m_Template")
                .objectReferenceValue as RectTransform;
            Assert.That(captionGraphic, Is.Not.Null);
            Assert.That(template, Is.Not.Null);
            Assert.That(captionGraphic.color.grayscale,
                Is.GreaterThan(0.8f));
            Assert.That(
                languageTransform.GetComponent<Image>().color.grayscale,
                Is.LessThan(0.2f));
            Assert.That(template.gameObject.activeSelf,
                Is.False);

            int currentIndex = (int)valueProperty.GetValue(nativeDropdown);
            valueProperty.SetValue(
                nativeDropdown,
                (currentIndex + 1) % options.Count);
            yield return null;
            Assert.That(settings.LanguageCode, Is.Not.EqualTo(initialLanguage));
            AssertLocalizedButton(
                firstView.transform,
                "Panel/Header/CloseButton",
                localization,
                "ui.settings.close");

            Button closeButton = RequireButton(
                firstView.transform,
                "Panel/Header/CloseButton");
            UGuiActionButtonView closeButtonView =
                RequireActionButtonView(closeButton);
            ClickThroughEventSystem(eventSystem, closeButton);
            Assert.That(closeButtonView.IsBusy, Is.True);
            yield return WaitForActionButtonIdle(
                closeButtonView,
                "closing Settings");
            yield return WaitForSettingsViewState(false);

            ClickThroughEventSystem(eventSystem, settingsButton);
            Assert.That(settingsButtonView.IsBusy, Is.True);
            yield return WaitForActionButtonIdle(
                settingsButtonView,
                "reopening Settings");
            yield return WaitForSettingsViewState(true);

            SettingsView reopenedView = FindSingleLoaded<SettingsView>(true);
            Assert.That(
                reopenedView.transform.parent.gameObject,
                Is.SameAs(firstPopup));

            closeButton = RequireButton(
                reopenedView.transform,
                "Panel/Header/CloseButton");
            closeButtonView = RequireActionButtonView(closeButton);
            ClickThroughEventSystem(eventSystem, closeButton);
            Assert.That(closeButtonView.IsBusy, Is.True);
            yield return WaitForActionButtonIdle(
                closeButtonView,
                "closing reopened Settings");
            yield return WaitForSettingsViewState(false);

            Task shutdownTask = bootstrap.ShutdownAsync().AsTask();
            yield return WaitForTask(shutdownTask, "application shutdown");
            shutdownTask.GetAwaiter().GetResult();

            Assert.That(bootstrap.Application, Is.Null);
            Assert.That(FindLoaded<SettingsView>(false), Is.Empty);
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

        private static void AssertLocalizedButton(
            Transform root,
            string path,
            ILocalizationService localization,
            string key)
        {
            Button button = RequireButton(root, path);
            string label = ReadText(button.transform);
            Assert.That(label, Is.EqualTo(localization.Get(key)));
            Assert.That(label, Is.Not.EqualTo("Action"));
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

        private static string GetOptionText(object option)
        {
            Assert.That(option, Is.Not.Null);
            PropertyInfo textProperty = option.GetType().GetProperty("text");
            Assert.That(textProperty, Is.Not.Null);
            return textProperty.GetValue(option) as string;
        }

        private static UGuiActionButtonView RequireActionButtonView(
            Button button)
        {
            UGuiActionButtonView view =
                button.GetComponent<UGuiActionButtonView>();
            Assert.That(
                view,
                Is.Not.Null,
                $"Button '{button.name}' has no ActionButton view.");
            return view;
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

        private static IEnumerator WaitForActiveSettingsView()
        {
            return WaitForSettingsViewState(true);
        }

        private static IEnumerator WaitForActionButtonIdle(
            UGuiActionButtonView buttonView,
            string operationName)
        {
            Assert.That(buttonView, Is.Not.Null);
            float deadline = Time.realtimeSinceStartup + UiTimeoutSeconds;
            while (buttonView.IsBusy &&
                   Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(
                buttonView.IsBusy,
                Is.False,
                $"Timed out while waiting for {operationName}.");
        }

        private static IEnumerator WaitForSettingsViewState(bool isActive)
        {
            float deadline = Time.realtimeSinceStartup + UiTimeoutSeconds;
            while ((FindLoaded<SettingsView>(true).Count > 0) != isActive &&
                   Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(
                FindLoaded<SettingsView>(true).Count > 0,
                Is.EqualTo(isActive));
        }

        private static IEnumerator WaitForTask(Task task, string operationName)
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
