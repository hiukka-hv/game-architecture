using Game.Tests.Samples;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using Game.Menu;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Platforms.Unity.Presentation;
using UnityArchitect.Platforms.Unity.Presentation.MVP;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Platforms.Unity.UINavigation;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Presentation;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Scene;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace Game.Tests
{
    public sealed class MenuUINavigationCompositionTests
    {
        private const string MenuScenePath =
            "Assets/Game/Shell/Menu/Scenes/Menu.unity";
        private const string MenuScreenPath =
            "Assets/Game/Shell/Menu/Prefabs/MenuScreen.prefab";
        private const string LocalizedTextPath =
            "Assets/Game/Shell/Shared/Prefabs/Text/LocalizedText.prefab";
        private const string ActionButtonPath =
            "Assets/Game/Shell/Shared/Prefabs/Controls/ActionButton.prefab";
        [Test]
        public void MenuScene_WhenImported_ComposesOneAutomaticResidentScreen()
        {
            UnityScene scene =
                EditorSceneManager.OpenPreviewScene(MenuScenePath);

            try
            {
                MenuScreenMount mount = FindSingle<MenuScreenMount>(scene);
                MenuScreenConfig config = new SerializedObject(mount)
                    .FindProperty("config").objectReferenceValue as MenuScreenConfig;
                Assert.That(config, Is.Not.Null);
                Assert.That(config.Prefab, Is.SameAs(LoadPrefab(MenuScreenPath)));
                Assert.That(mount.transform.parent.name, Is.EqualTo("MenuCanvas"));
                Assert.That(mount.transform.GetSiblingIndex(), Is.EqualTo(0), "The screen draws below PopupRoot.");
                PrefabUtility.InstantiatePrefab(config.Prefab, mount.transform);

                UnitySceneRoot root = FindSingle<UnitySceneRoot>(scene);
                UnityLocalSceneServiceScope serviceScope =
                    FindSingle<UnityLocalSceneServiceScope>(scene);
                UnityUINavigationInstaller installer =
                    FindSingle<UnityUINavigationInstaller>(scene);
                UnityUINavigationScreen screen =
                    FindSingle<UnityUINavigationScreen>(scene);
                UnityUINavigationScopeLifecycleBridge bridge =
                    FindSingle<UnityUINavigationScopeLifecycleBridge>(scene);
                UnityUIScope uiScope = FindSingle<UnityUIScope>(scene);
                UnityLocalizationScope localizationScope =
                    FindSingle<UnityLocalizationScope>(scene);
                MenuView menuView = FindSingle<MenuView>(scene);
                MenuPresenterBinder menuBinder =
                    FindSingle<MenuPresenterBinder>(scene);
                UnityMvpUiScopeParticipant mvpParticipant =
                    FindSingle<UnityMvpUiScopeParticipant>(scene);

                Assert.That(
                    serviceScope.transform.IsChildOf(root.transform),
                    Is.True);
                Assert.That(
                    installer.transform.IsChildOf(serviceScope.transform) ||
                    installer.transform == serviceScope.transform,
                    Is.True);
                Assert.That(screen.Route, Is.EqualTo("screens/menu"));
                Assert.That(bridge.gameObject, Is.SameAs(screen.gameObject));
                Assert.That(uiScope.gameObject, Is.SameAs(screen.gameObject));
                Transform view = screen.transform.Find("View");
                Transform mvpScope = screen.transform.Find("MvpScope");
                Transform presenter = mvpScope?.Find("Presenter");
                Assert.That(view, Is.Not.Null);
                Assert.That(mvpScope, Is.Not.Null);
                Assert.That(presenter, Is.Not.Null);
                Assert.That(
                    localizationScope.gameObject,
                    Is.SameAs(view.gameObject));
                Assert.That(
                    menuView.gameObject,
                    Is.SameAs(view.gameObject));
                Assert.That(
                    menuBinder.gameObject,
                    Is.SameAs(presenter.gameObject));
                Assert.That(
                    mvpParticipant.gameObject,
                    Is.SameAs(mvpScope.gameObject));

                SerializedObject serializedInstaller =
                    new SerializedObject(installer);
                Assert.That(
                    serializedInstaller.FindProperty("targets").arraySize,
                    Is.Zero);
                Assert.That(
                    serializedInstaller
                        .FindProperty("initialScreenRoute")
                        .stringValue,
                    Is.EqualTo("screens/menu"));
                Assert.That(
                    serializedInstaller.FindProperty("catalogs").arraySize,
                    Is.EqualTo(1));
                Transform popupRoot = serializedInstaller
                    .FindProperty("popupRoot")
                    .objectReferenceValue as Transform;
                Assert.That(popupRoot, Is.Not.Null);
                Assert.That(popupRoot.name, Is.EqualTo("PopupRoot"));

                GameObject menuScreen = LoadPrefab(MenuScreenPath);
                Assert.That(
                    PrefabUtility.GetCorrespondingObjectFromSource(
                        screen.gameObject),
                    Is.SameAs(menuScreen));

                Transform title = screen.transform.Find(
                    "View/VisualRoot/Content/Center/TitleText");
                Assert.That(title, Is.Not.Null);
                Assert.That(
                    PrefabUtility.GetCorrespondingObjectFromOriginalSource(
                        title.gameObject),
                    Is.SameAs(LoadPrefab(LocalizedTextPath)));
                Transform startButton =
                    screen.transform.Find(
                        "View/VisualRoot/Content/Center/StartButton");
                Assert.That(startButton, Is.Not.Null);
                Assert.That(
                    PrefabUtility.GetCorrespondingObjectFromOriginalSource(
                        startButton.gameObject),
                    Is.SameAs(LoadPrefab(ActionButtonPath)));
                Transform settingsButton =
                    screen.transform.Find(
                        "View/VisualRoot/Header/TopRight/SettingsButton");
                Assert.That(settingsButton, Is.Not.Null);
                Assert.That(
                    PrefabUtility.GetCorrespondingObjectFromOriginalSource(
                        settingsButton.gameObject),
                    Is.SameAs(LoadPrefab(ActionButtonPath)));
                RectTransform settingsRect =
                    settingsButton.GetComponent<RectTransform>();
                Assert.That(settingsRect.anchorMin, Is.EqualTo(Vector2.one));
                Assert.That(settingsRect.anchorMax, Is.EqualTo(Vector2.one));
                Assert.That(settingsRect.pivot, Is.EqualTo(Vector2.one));
                Assert.That(settingsRect.anchoredPosition.x, Is.LessThan(0f));
                Assert.That(settingsRect.anchoredPosition.y, Is.LessThan(0f));
                Transform shopButton =
                    screen.transform.Find(
                        "View/VisualRoot/Header/TopRight/ShopButton");
                Assert.That(shopButton, Is.Not.Null);
                Assert.That(
                    PrefabUtility.GetCorrespondingObjectFromOriginalSource(
                        shopButton.gameObject),
                    Is.SameAs(LoadPrefab(ActionButtonPath)));
                RectTransform shopRect =
                    shopButton.GetComponent<RectTransform>();
                Assert.That(shopRect.anchorMin, Is.EqualTo(Vector2.one));
                Assert.That(shopRect.anchorMax, Is.EqualTo(Vector2.one));
                Assert.That(shopRect.pivot, Is.EqualTo(Vector2.one));
                Assert.That(
                    shopRect.anchoredPosition.y,
                    Is.LessThan(settingsRect.anchoredPosition.y));
                menuView.ValidateConfiguration();
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public async Task MenuScene_WhenLifecycleRuns_EntersScreenAndUiScopes()
        {
            UnityScene scene =
                EditorSceneManager.OpenPreviewScene(MenuScenePath);
            IApplication application = null;
            UnitySceneRoot root = null;

            try
            {
                root = FindSingle<UnitySceneRoot>(scene);

                ApplicationBuilder builder = new ApplicationBuilder();
                builder.Services.AddSingleton<IInputSource>(
                    new TestInputSource());
                builder.Modules.Add(new InputModule());
                builder.Modules.Add(new SceneModule(new SceneRegistry()));
                builder.Modules.Add(new UnitySceneModule());
                builder.Services.AddLocalization(
                    new[]
                    {
                        new LocalizationTable(
                            "en",
                            new Dictionary<string, string>
                            {
                                ["ui.menu.title"] = "Main Menu",
                                ["ui.menu.start"] = "Start",
                                ["ui.menu.settings"] = "Settings",
                                ["ui.menu.shop"] = "Shop"
                            })
                    },
                    "en");
                builder.Services.AddSingleton<ILogService>(
                    new NoopLogService());
                builder.Services.AddSingleton<IApplicationRouteNavigator>(
                    new NoopRouteNavigator());
                builder.Services.AddSingleton(SampleRouting.Load());
                builder.Services.AddSingleton<IUiSensoryFeedbackService>(
                    new NoopSensoryFeedbackService());
                builder.Services.AddSingleton<IUnityResourceService>(
                    new NoopUnityResourceService());
                builder.Services.AddSingleton<IResourceService>(
                    new NoopResourceService());
                application = builder.Build();

                await root.InitializeAsync(application.Services);
                await root.EnterAsync();

                // The Menu scene mounts MenuScreen from MenuScreenConfig when it initializes.
                UnityUIScope uiScope = FindSingle<UnityUIScope>(scene);
                UnityLocalizationScope localizationScope =
                    FindSingle<UnityLocalizationScope>(scene);
                UnityUINavigationScreen screen =
                    FindSingle<UnityUINavigationScreen>(scene);
                CanvasGroup canvasGroup =
                    screen.transform.Find("View")
                        .GetComponent<CanvasGroup>();

                Assert.That(root.IsInitialized, Is.True);
                Assert.That(root.IsEntered, Is.True);
                Assert.That(uiScope.IsInitialized, Is.True);
                Assert.That(uiScope.IsEntered, Is.True);
                Assert.That(uiScope.ParticipantCount, Is.EqualTo(5), "five Menu participants");
                Assert.That(localizationScope.IsInitialized, Is.True);
                Assert.That(localizationScope.BindingCount, Is.EqualTo(4), "four Menu texts");
                Assert.That(
                    ReadText(screen.transform.Find(
                        "View/VisualRoot/Content/Center/TitleText")),
                    Is.EqualTo("Main Menu"));
                Assert.That(
                    ReadText(screen.transform.Find(
                        "View/VisualRoot/Content/Center/StartButton")),
                    Is.EqualTo("Start"));
                Assert.That(
                    ReadText(screen.transform.Find(
                        "View/VisualRoot/Header/TopRight/SettingsButton")),
                    Is.EqualTo("Settings"));
                Assert.That(
                    ReadText(screen.transform.Find(
                        "View/VisualRoot/Header/TopRight/ShopButton")),
                    Is.EqualTo("Shop"));
                Assert.That(screen.gameObject.activeSelf, Is.True);
                Assert.That(canvasGroup.alpha, Is.EqualTo(1f));
                Assert.That(canvasGroup.interactable, Is.True);
                Assert.That(canvasGroup.blocksRaycasts, Is.True);
            }
            finally
            {
                if (root != null)
                {
                    await root.ShutdownAsync();
                }

                if (application != null)
                {
                    await application.ShutdownAsync();
                    application.Dispose();
                }

                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static T FindSingle<T>(UnityScene scene)
            where T : Component
        {
            T[] components = scene
                .GetRootGameObjects()
                .SelectMany(root =>
                    root.GetComponentsInChildren<T>(true))
                .ToArray();
            Assert.That(
                components,
                Has.Length.EqualTo(1),
                $"Menu scene must contain exactly one {typeof(T).Name}.");
            return components[0];
        }

        private static string ReadText(Transform root)
        {
            MonoBehaviour text = root
                .GetComponentsInChildren<MonoBehaviour>(true)
                .Single(value =>
                    value != null &&
                    value.GetType().FullName ==
                    "TMPro.TextMeshProUGUI");
            return text.GetType().GetProperty("text")
                ?.GetValue(text) as string;
        }

        private static GameObject LoadPrefab(string path)
        {
            GameObject prefab =
                AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.That(prefab, Is.Not.Null, $"Missing prefab at {path}.");
            return prefab;
        }

        private static T LoadAsset<T>(string path)
            where T : UnityEngine.Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.That(asset, Is.Not.Null, $"Asset '{path}' is missing.");
            return asset;
        }

        private sealed class NoopUnityResourceService :
            IUnityResourceService
        {
            public Task<IUnityResourceInstanceHandle>
                InstantiateHandleAsync(
                    string key,
                    Transform parent = null,
                    bool instantiateInWorldSpace = false,
                    CancellationToken cancellationToken = default)
            {
                return Task.FromException<IUnityResourceInstanceHandle>(
                    new InvalidOperationException(
                        "The composition test does not instantiate popups."));
            }
        }

        private sealed class NoopResourceService : IResourceService
        {
            public Task<bool> ExistsAsync<TResource>(string key, CancellationToken cancellationToken = default)
                => Task.FromResult(false);

            public Task<IResourceHandle<TResource>> LoadAsync<TResource>(
                string key,
                CancellationToken cancellationToken = default)
            {
                return Task.FromException<IResourceHandle<TResource>>(
                    new InvalidOperationException(
                        "The catalog does not preload its popup."));
            }
        }

        private sealed class NoopLogService : ILogService
        {
            public ILogService ForSource(string source) => this;

            public bool IsEnabled(LogLevel level) => false;

            public void Log(LogLevel level, string message)
            {
            }

            public void Log(
                LogLevel level,
                string message,
                Exception exception)
            {
            }
        }

        private sealed class NoopSensoryFeedbackService :
            IUiSensoryFeedbackService
        {
            public Task PlayAsync(
                UiSensoryFeedbackCue cue,
                CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }
        }

        private sealed class NoopRouteNavigator :
            IApplicationRouteNavigator
        {
            public ApplicationRoute CurrentRoute { get; private set; }

            public bool IsNavigating => false;

            public UniTask NavigateAsync(
                ApplicationRoute targetRoute,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                CurrentRoute = targetRoute;
                return UniTask.CompletedTask;
            }
        }

        private sealed class TestInputSource : IInputSource
        {
            public IReadOnlyList<IInputMap> Maps { get; } =
                new[] { new TestInputMap() };
        }

        private sealed class TestInputMap : IInputMap
        {
            private readonly IInputAction[] _actions =
            {
                new TestInputAction("Start"),
                new TestInputAction("Back")
            };

            public string Id => "Menu";
            public bool IsEnabled { get; private set; }
            public IReadOnlyList<IInputAction> Actions => _actions;

            public void Enable() => IsEnabled = true;
            public void Disable() => IsEnabled = false;

            public bool ContainsAction(string actionId) =>
                Find(actionId) != null;

            public bool TryGetAction(
                string actionId,
                out IInputAction action)
            {
                action = Find(actionId);
                return action != null;
            }

            private IInputAction Find(string actionId)
            {
                for (int index = 0; index < _actions.Length; index++)
                {
                    if (string.Equals(actionId, _actions[index].Id, StringComparison.Ordinal))
                    {
                        return _actions[index];
                    }
                }

                return null;
            }

            public IInputAction GetAction(string actionId)
            {
                if (!TryGetAction(actionId, out IInputAction action))
                {
                    throw new InvalidOperationException(
                        $"Input action '{actionId}' is not registered.");
                }

                return action;
            }

            public bool TryGetValueAction<TValue>(
                string actionId,
                out IInputValueAction<TValue> action)
            {
                action = null;
                return false;
            }

            public IInputValueAction<TValue> GetValueAction<TValue>(
                string actionId)
            {
                throw new InvalidOperationException(
                    $"Value input action '{actionId}' is not registered.");
            }
        }

        private sealed class TestInputAction : IInputAction
        {
            public string Id { get; }

            public TestInputAction(string id)
            {
                Id = id;
            }

            public bool IsEnabled => true;
            public InputActionPhase Phase => InputActionPhase.Waiting;

            public event Action Started
            {
                add { }
                remove { }
            }

            public event Action Performed
            {
                add { }
                remove { }
            }

            public event Action Canceled
            {
                add { }
                remove { }
            }
        }
    }
}
