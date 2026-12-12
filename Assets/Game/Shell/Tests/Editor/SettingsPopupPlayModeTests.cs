using System.Collections;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Menu;
using Game.ApplicationRouting;
using Game.Persistent;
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
    [Category("Integration")]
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
        public IEnumerator Startup_WhenAccountInstallerComposed_ReachesMenuWithSharedAccountService()
        {
            yield return new EnterPlayMode();
            UnityApplicationBootstrap bootstrap = FindLoadedBootstrap();
            if (bootstrap == null)
            {
                AsyncOperation loadOperation = SceneManager.LoadSceneAsync(
                    BootstrapSceneName, LoadSceneMode.Single);
                Assert.That(loadOperation, Is.Not.Null);
                yield return loadOperation;
                bootstrap = FindRequiredLoadedBootstrap();
            }
            Task startupTask = bootstrap.WaitForStartupAsync().AsTask();
            yield return WaitForTask(startupTask, "startup with the account installer");
            startupTask.GetAwaiter().GetResult();
            ISharedServiceProvider shared = bootstrap.Application.Services
                .GetRequiredService<ISharedServiceProvider>();
            Assert.That(shared.GetRequiredService<GamePlayerAccountService>(), Is.Not.Null);
            Assert.That(FindSingleLoaded<MenuView>(true), Is.Not.Null);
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
            yield return null;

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
            SerializedObject menuSerialized = new SerializedObject(menuView);
            Component settingsControl = menuSerialized.FindProperty("settingsButton")
                .objectReferenceValue as Component;
            Assert.That(settingsControl, Is.Not.Null);
            Button settingsButton = settingsControl.GetComponent<Button>();
            Assert.That(settingsButton, Is.Not.Null);
            UGuiActionButtonView settingsButtonView =
                RequireActionButtonView(settingsButton);

            yield return ClickThroughEventSystem(eventSystem, settingsButton);
            Assert.That(settingsButtonView.IsBusy, Is.True);
            yield return WaitForActionButtonIdle(
                settingsButtonView,
                "opening Settings");
            yield return WaitForActiveSettingsView();

            SettingsView firstView = FindSingleLoaded<SettingsView>(true);
            GameObject firstPopup = firstView.transform.parent.gameObject;
            firstView.ValidateConfiguration();
            AccountSettingsView accountView = firstView.GetComponent<AccountSettingsView>();
            Assert.That(accountView, Is.Not.Null);
            accountView.ValidateConfiguration();
            Transform accountPanel = firstView.transform.Find("VisualRoot/Panel/AccountPanel");
            yield return ClickThroughEventSystem(eventSystem,
                RequireButton(firstView.transform, "VisualRoot/Panel/Header/AccountButton"));
            Assert.That(accountPanel.gameObject.activeSelf, Is.True);
            Assert.That(firstView.transform.Find("VisualRoot/Panel/Content").gameObject.activeSelf, Is.False);
            Assert.That(accountPanel.Find("AccountViewport/AccountContent/Providers").childCount, Is.EqualTo(1));
            Assert.That(accountPanel.Find("AccountViewport/AccountContent/LocalSection/LocalActions/Action_local"),
                Is.Not.Null);
            Assert.That(accountPanel.Find("AccountViewport/AccountContent/CloudSection/LoadConfirmation")
                .gameObject.activeSelf, Is.False);
            if (!Application.isBatchMode)
            {
                // A batch run renders no frames, so the visual capture is only taken in an interactive Editor.
                Task capture = CaptureAccountScreenshotAsync().AsTask();
                yield return WaitForTask(capture, "capturing the rendered account panel");
                capture.GetAwaiter().GetResult();
            }

            RectTransform localAction = (RectTransform)accountPanel.Find(
                "AccountViewport/AccountContent/LocalSection/LocalActions/Action_local");
            Assert.That(localAction.rect.height, Is.GreaterThanOrEqualTo(48f),
                "Layout must preserve a usable button target, not only render its label.");
            Assert.That(accountPanel.Find("AccountViewport").GetComponent<ScrollRect>().verticalScrollbar,
                Is.Not.Null);
            yield return ClickThroughEventSystem(eventSystem,
                RequireButton(firstView.transform, "VisualRoot/Panel/AccountPanel/AccountBackButton"));
            Assert.That(accountPanel.gameObject.activeSelf, Is.False);
            Assert.That(firstView.transform.Find("VisualRoot/Panel/Content").gameObject.activeSelf, Is.True);

            AssertLocalizedButton(
                firstView.transform,
                "VisualRoot/Panel/Header/CloseButton",
                localization,
                "ui.settings.close");
            AssertLocalizedButton(
                firstView.transform,
                "VisualRoot/Panel/Footer/ResetButton",
                localization,
                "ui.settings.reset");
            AssertLocalizedButton(
                firstView.transform,
                "VisualRoot/Panel/Footer/SaveButton",
                localization,
                "ui.settings.save");

            GameSettings settings = sharedServices
                .GetRequiredService<GameSettings>();
            string initialLanguage = settings.LanguageCode;
            Transform languageTransform = firstView.transform.Find(
                "VisualRoot/Panel/Content/PreferencesSection/LanguageRow/Dropdown");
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
                "VisualRoot/Panel/Header/CloseButton",
                localization,
                "ui.settings.close");

            Button closeButton = RequireButton(
                firstView.transform,
                "VisualRoot/Panel/Header/CloseButton");
            UGuiActionButtonView closeButtonView =
                RequireActionButtonView(closeButton);
            yield return ClickThroughEventSystem(eventSystem, closeButton);
            Assert.That(closeButtonView.IsBusy, Is.True);
            yield return WaitForActionButtonIdle(
                closeButtonView,
                "closing Settings");
            yield return WaitForSettingsViewState(false);

            yield return ClickThroughEventSystem(eventSystem, settingsButton);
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
                "VisualRoot/Panel/Header/CloseButton");
            closeButtonView = RequireActionButtonView(closeButton);
            yield return ClickThroughEventSystem(eventSystem, closeButton);
            Assert.That(closeButtonView.IsBusy, Is.True);
            yield return WaitForActionButtonIdle(
                closeButtonView,
                "closing reopened Settings");
            yield return WaitForSettingsViewState(false);

            GamePlayerProgressService progress = sharedServices.GetRequiredService<GamePlayerProgressService>();
            // Closing Settings schedules a debounced save; settle it so it cannot overlap the checkpoint save.
            Task settle = sharedServices.GetRequiredService<GameSettingsPersistence>().FlushAsync();
            yield return WaitForTask(settle, "flushing the scheduled settings save");
            settle.GetAwaiter().GetResult();
            // Closing Settings may still be persisting; a checkpoint save needs the session idle.
            float idleDeadline = Time.realtimeSinceStartup + OperationTimeoutSeconds;
            while (!progress.CanEditData && Time.realtimeSinceStartup < idleDeadline)
            {
                yield return null;
            }

            Assert.That(progress.CanEditData, Is.True, "The progress session did not become idle.");
            Task saveGame = progress.SaveAsync();
            yield return WaitForTask(saveGame, "saving the complete game checkpoint");
            saveGame.GetAwaiter().GetResult();
            string savedLanguage = settings.LanguageCode;
            Assert.That(progress.Session.DurableCheckpoint.Snapshot.Sections.Count, Is.GreaterThanOrEqualTo(4));
            Assert.That(progress.Session.Read(GameSettingsProgressDefinition.Definition).Value.LanguageCode,
                Is.EqualTo(savedLanguage));
            // Local Settings auto-save stays active. Keep the selected durable source stable here;
            // different-value cloud replacement is covered by the isolated full-envelope fixture.
            Task restoreGame = sharedServices.GetRequiredService<GamePlayerProgressLoadFlow>().LoadSavedAsync(
                bootstrap.Application.Services.GetRequiredService<IApplicationRouteRestart>());
            yield return WaitForTask(restoreGame, "restoring game data through the production Init route");
            restoreGame.GetAwaiter().GetResult();
            Assert.That(settings.LanguageCode, Is.EqualTo(savedLanguage));
            Assert.That(FindSingleLoaded<MenuView>(true), Is.Not.Null);

            Task shutdownTask = bootstrap.ShutdownAsync().AsTask();
            yield return WaitForTask(shutdownTask, "application shutdown");
            shutdownTask.GetAwaiter().GetResult();

            Assert.That(bootstrap.Application, Is.Null);
            Assert.That(FindLoaded<SettingsView>(false), Is.Empty);
        }

        private static async UniTask CaptureAccountScreenshotAsync()
        {
            await UniTask.WaitForEndOfFrame();
            Texture2D screenshot = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                File.WriteAllBytes(Path.Combine(Path.GetTempPath(), "player-cloud-settings.png"),
                    screenshot.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.Destroy(screenshot);
            }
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

        private static string DescribeLayout(Transform target)
        {
            System.Text.StringBuilder description = new System.Text.StringBuilder();
            for (Transform current = target; current != null; current = current.parent)
            {
                description.Append(current.name).Append(" position=").Append(current.position)
                    .Append(" scale=").Append(current.lossyScale);
                if (current is RectTransform rect)
                {
                    description.Append(" rect=").Append(rect.rect);
                }
                description.Append("; ");
            }
            return description.ToString();
        }

        private static IEnumerator ClickThroughEventSystem(EventSystem eventSystem, Button button)
        {
            Task click = ClickInPlayerLoopAsync(eventSystem, button).AsTask();
            yield return WaitForTask(click, "dispatching pointer input in the player loop");
            click.GetAwaiter().GetResult();
        }

        private static async UniTask ClickInPlayerLoopAsync(
            EventSystem eventSystem,
            Button button)
        {
            // Edit Mode UnityTest continuations can observe an Editor viewport's Screen size.
            // Dispatch where the real EventSystem handles input and Game View owns the viewport.
            await UniTask.Yield(PlayerLoopTiming.Update);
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
                $"EventSystem did not raycast button '{button.name}' at {position}; " +
                $"screen={Screen.width}x{Screen.height}, rect={rect.rect}, " +
                $"canvas={canvas.name}/{canvas.renderMode}/{canvas.isActiveAndEnabled}/" +
                $"{canvas.pixelRect}/scale={canvas.scaleFactor}, " +
                $"ancestors={DescribeLayout(button.transform)}, " +
                $"buttonActive={button.gameObject.activeInHierarchy}, hits={results.Count}.");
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
