using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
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
            "Assets/Game/Scenes/Application/Menu.unity";
        private const string MenuScreenPath =
            "Assets/Game/Presentation/Prefabs/Screens/Menu/MenuScreen.prefab";
        private const string LocalizedTextPath =
            "Assets/Game/Presentation/Prefabs/Text/LocalizedText.prefab";
        private const string ActionButtonPath =
            "Assets/Game/Presentation/Prefabs/Controls/ActionButton.prefab";

        [Test]
        public void MenuScene_WhenImported_ComposesOneAutomaticResidentScreen()
        {
            UnityScene scene =
                EditorSceneManager.OpenPreviewScene(MenuScenePath);

            try
            {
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
                Assert.That(
                    localizationScope.gameObject,
                    Is.SameAs(screen.gameObject));
                Assert.That(menuView.gameObject, Is.SameAs(screen.gameObject));
                Assert.That(menuBinder.gameObject, Is.SameAs(screen.gameObject));
                Assert.That(
                    mvpParticipant.gameObject,
                    Is.SameAs(screen.gameObject));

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

                Transform title = screen.transform.Find("TitleText");
                Assert.That(title, Is.Not.Null);
                Assert.That(
                    PrefabUtility.GetCorrespondingObjectFromOriginalSource(
                        title.gameObject),
                    Is.SameAs(LoadPrefab(LocalizedTextPath)));
                Transform startButton =
                    screen.transform.Find("StartButton");
                Assert.That(startButton, Is.Not.Null);
                Assert.That(
                    PrefabUtility.GetCorrespondingObjectFromOriginalSource(
                        startButton.gameObject),
                    Is.SameAs(LoadPrefab(ActionButtonPath)));
                Transform settingsButton =
                    screen.transform.Find("SettingsButton");
                Assert.That(settingsButton, Is.Not.Null);
                Assert.That(
                    PrefabUtility.GetCorrespondingObjectFromOriginalSource(
                        settingsButton.gameObject),
                    Is.SameAs(LoadPrefab(ActionButtonPath)));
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
                UnityUIScope uiScope = FindSingle<UnityUIScope>(scene);
                UnityLocalizationScope localizationScope =
                    FindSingle<UnityLocalizationScope>(scene);
                UnityUINavigationScreen screen =
                    FindSingle<UnityUINavigationScreen>(scene);
                CanvasGroup canvasGroup =
                    screen.GetComponent<CanvasGroup>();

                ApplicationBuilder builder = new ApplicationBuilder();
                builder.Modules.Add(new SceneModule(new SceneRegistry()));
                builder.Modules.Add(new UnitySceneModule());
                builder.Services.AddLocalization(
                    new[]
                    {
                        new LocalizationTable(
                            "en",
                            new Dictionary<string, string>())
                    },
                    "en");
                builder.Services.AddSingleton<ILogService>(
                    new NoopLogService());
                builder.Services.AddSingleton<IUiSensoryFeedbackService>(
                    new NoopSensoryFeedbackService());
                builder.Services.AddSingleton<IUnityResourceService>(
                    new NoopUnityResourceService());
                builder.Services.AddSingleton<IResourceService>(
                    new NoopResourceService());
                application = builder.Build();

                await root.InitializeAsync(application.Services);
                await root.EnterAsync();

                Assert.That(root.IsInitialized, Is.True);
                Assert.That(root.IsEntered, Is.True);
                Assert.That(uiScope.IsInitialized, Is.True);
                Assert.That(uiScope.IsEntered, Is.True);
                Assert.That(uiScope.ParticipantCount, Is.EqualTo(3));
                Assert.That(localizationScope.IsInitialized, Is.True);
                Assert.That(localizationScope.BindingCount, Is.EqualTo(2));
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

        private static GameObject LoadPrefab(string path)
        {
            GameObject prefab =
                AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.That(prefab, Is.Not.Null, $"Missing prefab at {path}.");
            return prefab;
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

            public Task<GameObject> InstantiateAsync(
                string key,
                Transform parent = null,
                bool instantiateInWorldSpace = false,
                CancellationToken cancellationToken = default)
            {
                return Task.FromException<GameObject>(
                    new InvalidOperationException(
                        "The composition test does not instantiate popups."));
            }

            public void ReleaseInstance(GameObject instance)
            {
            }
        }

        private sealed class NoopResourceService : IResourceService
        {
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
    }
}
