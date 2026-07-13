using System;
using System.Collections.Generic;
using System.IO;
using Game.Bootstrap;
using Game.Flow;
using Game.Loading;
using Game.Persistent;
using Game.Settings;
using Game.Splash;
using Game.Startup;
using TMPro;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Audio;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.GameFlow;
using PackageManagerInfo = UnityEditor.PackageManager.PackageInfo;
using GameScene = UnityArchitect.GameFlow.Scene.GameScene;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace Game.Editor
{
    // Rebuilds a runnable sample project from deterministic serialized defaults.
    [InitializeOnLoad]
    public static class GameProjectSetup
    {
        private const string RequestPath =
            "Assets/Game/Editor/RunGameProjectSetup.once";

        private const string ConfigDirectory =
            "Assets/Game/Configs";

        private const string BootstrapScenePath =
            "Assets/Scenes/Bootstrap.unity";

        private const string SplashScenePath =
            "Assets/Scenes/Splash.unity";

        private const string LoadingScenePath =
            "Assets/Scenes/Loading.unity";

        private const string MenuScenePath =
            "Assets/Scenes/Menu.unity";

        private const string PersistentScenePath =
            "Assets/Scenes/Persistent.unity";

        private const string SplashAddress = "Scenes/Splash";
        private const string LoadingAddress = "Scenes/Loading";
        private const string MenuAddress = "Scenes/Menu";
        private const string PersistentAddress = "Scenes/Persistent";

        private const string DefaultFontPath =
            "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        static GameProjectSetup()
        {
            EditorApplication.delayCall += RunRequestedSetup;
        }

        [MenuItem("Tools/Unity Architect/Setup Game Project")]
        public static void RunInteractive()
        {
            bool confirmed =
                EditorUtility.DisplayDialog(
                    "Rebuild generated game project?",
                    "This recreates the Bootstrap, Splash, Loading, Menu, and " +
                    "Persistent scenes from defaults. Manual changes in those " +
                    "scenes will be overwritten.",
                    "Rebuild",
                    "Cancel");

            if (!confirmed)
            {
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Run();
        }

        public static void RunFromCommandLine()
        {
            Run();
        }

        private static void RunRequestedSetup()
        {
            if (!File.Exists(Path.GetFullPath(RequestPath)))
            {
                return;
            }

            if (EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += RunRequestedSetup;
                return;
            }

            UnityScene activeScene =
                SceneManager.GetActiveScene();

            if (activeScene.IsValid() && activeScene.isDirty)
            {
                Debug.LogWarning(
                    "Game project setup is waiting because the active scene has unsaved changes. " +
                    "Save it, then run Tools/Unity Architect/Setup Game Project.");

                return;
            }

            try
            {
                Run();
                AssetDatabase.DeleteAsset(RequestPath);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private static void Run()
        {
            EnsureFolder("Assets/Game");
            EnsureFolder(ConfigDirectory);
            EnsureFolder("Assets/Scenes");

            TMP_FontAsset font = EnsureTmpResources();

            SceneCatalog sceneCatalog =
                GetOrCreateAsset<SceneCatalog>(
                    $"{ConfigDirectory}/SceneCatalog.asset");

            GameScene splashScene =
                GetOrCreateSubAsset<GameScene>(
                    sceneCatalog,
                    "SplashScene");

            GameScene loadingScene =
                GetOrCreateSubAsset<GameScene>(
                    sceneCatalog,
                    "LoadingScene");

            GameScene menuScene =
                GetOrCreateSubAsset<GameScene>(
                    sceneCatalog,
                    "MenuScene");

            GameScene persistentScene =
                GetOrCreateSubAsset<GameScene>(
                    sceneCatalog,
                    "PersistentScene");

            GameFlowPipelineConfig flowPipelineConfig =
                GetOrCreateAsset<GameFlowPipelineConfig>(
                    $"{ConfigDirectory}/GameFlowPipelineConfig.asset");

            EnterSplashGameFlowStep enterSplashStep =
                GetOrCreateSubAsset<EnterSplashGameFlowStep>(
                    flowPipelineConfig,
                    "EnterSplashStep");

            PlaySplashEnterGameFlowStep playSplashEnterStep =
                GetOrCreateSubAsset<PlaySplashEnterGameFlowStep>(
                    flowPipelineConfig,
                    "PlaySplashEnterStep");

            InitializeCoreGameFlowStep initializeCoreStep =
                GetOrCreateSubAsset<InitializeCoreGameFlowStep>(
                    flowPipelineConfig,
                    "InitializeCoreStep");

            EnterLoadingGameFlowStep enterLoadingStep =
                GetOrCreateSubAsset<EnterLoadingGameFlowStep>(
                    flowPipelineConfig,
                    "EnterLoadingStep");

            InitializeGameGameFlowStep initializeGameStep =
                GetOrCreateSubAsset<InitializeGameGameFlowStep>(
                    flowPipelineConfig,
                    "InitializeGameStep");

            LoadSceneGameFlowStep loadMenuSceneStep =
                GetOrCreateSubAsset<LoadSceneGameFlowStep>(
                    flowPipelineConfig,
                    "LoadMenuSceneStep");

            LoadingGameFlowPhaseScope loadingPhaseScope =
                GetOrCreateSubAsset<LoadingGameFlowPhaseScope>(
                    flowPipelineConfig,
                    "LoadingPhaseScope");

            EnterMenuGameFlowStep enterMenuStep =
                GetOrCreateSubAsset<EnterMenuGameFlowStep>(
                    flowPipelineConfig,
                    "EnterMenuStep");

            GameStartupConfig startupConfig =
                GetOrCreateAsset<GameStartupConfig>(
                    $"{ConfigDirectory}/GameStartupConfig.asset");

            SplashConfig splashConfig =
                GetOrCreateAsset<SplashConfig>(
                    $"{ConfigDirectory}/SplashConfig.asset");

            LoadingConfig loadingConfig =
                GetOrCreateAsset<LoadingConfig>(
                    $"{ConfigDirectory}/LoadingConfig.asset");

            TransitionConfig transitionConfig =
                GetOrCreateAsset<TransitionConfig>(
                    $"{ConfigDirectory}/TransitionConfig.asset");

            GameSettingsDefaults settingsDefaults =
                GetOrCreateAsset<GameSettingsDefaults>(
                    $"{ConfigDirectory}/GameSettingsDefaults.asset");

            ConfigureAssets(
                sceneCatalog,
                splashScene,
                loadingScene,
                menuScene,
                persistentScene,
                flowPipelineConfig,
                enterSplashStep,
                playSplashEnterStep,
                initializeCoreStep,
                enterLoadingStep,
                initializeGameStep,
                loadMenuSceneStep,
                loadingPhaseScope,
                enterMenuStep,
                startupConfig,
                splashConfig,
                loadingConfig,
                transitionConfig,
                settingsDefaults);

            // Import newly created ScriptableObjects before scenes reference them.
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(
                ImportAssetOptions.ForceSynchronousImport);

            sceneCatalog =
                LoadRequiredAsset<SceneCatalog>(
                    $"{ConfigDirectory}/SceneCatalog.asset");

            flowPipelineConfig =
                LoadRequiredAsset<GameFlowPipelineConfig>(
                    $"{ConfigDirectory}/GameFlowPipelineConfig.asset");

            startupConfig =
                LoadRequiredAsset<GameStartupConfig>(
                    $"{ConfigDirectory}/GameStartupConfig.asset");

            splashConfig =
                LoadRequiredAsset<SplashConfig>(
                    $"{ConfigDirectory}/SplashConfig.asset");

            loadingConfig =
                LoadRequiredAsset<LoadingConfig>(
                    $"{ConfigDirectory}/LoadingConfig.asset");

            transitionConfig =
                LoadRequiredAsset<TransitionConfig>(
                    $"{ConfigDirectory}/TransitionConfig.asset");

            settingsDefaults =
                LoadRequiredAsset<GameSettingsDefaults>(
                    $"{ConfigDirectory}/GameSettingsDefaults.asset");

            CreateSplashScene(font);
            CreateLoadingScene(font);
            CreateMenuScene(font);
            CreatePersistentScene();
            CreateBootstrapScene(
                sceneCatalog,
                flowPipelineConfig,
                startupConfig,
                splashConfig,
                loadingConfig,
                transitionConfig,
                settingsDefaults);

            ConfigureAddressables();
            ConfigureBuildSettings();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorSceneManager.OpenScene(
                BootstrapScenePath,
                OpenSceneMode.Single);

            Debug.Log(
                "Unity Architect game project setup completed successfully.");
        }

        private static TMP_FontAsset EnsureTmpResources()
        {
            TMP_FontAsset font =
                AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                    DefaultFontPath);

            if (font != null)
            {
                return font;
            }

            PackageManagerInfo package =
                PackageManagerInfo.FindForAssembly(
                    typeof(TMP_Text).Assembly);

            if (package == null)
            {
                throw new InvalidOperationException(
                    "Unable to locate the TextMesh Pro package.");
            }

            string packagePath =
                Path.Combine(
                    package.resolvedPath,
                    "Package Resources",
                    "TMP Essential Resources.unitypackage");

            if (!File.Exists(packagePath))
            {
                throw new FileNotFoundException(
                    "TMP Essential Resources package was not found.",
                    packagePath);
            }

            AssetDatabase.ImportPackage(
                packagePath,
                false);

            AssetDatabase.Refresh(
                ImportAssetOptions.ForceSynchronousImport);

            font =
                AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                    DefaultFontPath);

            return font != null
                ? font
                : throw new InvalidOperationException(
                    "TMP Essential Resources import did not create the default font asset.");
        }

        private static void ConfigureAssets(
            SceneCatalog sceneCatalog,
            GameScene splashScene,
            GameScene loadingScene,
            GameScene menuScene,
            GameScene persistentScene,
            GameFlowPipelineConfig flowPipelineConfig,
            EnterSplashGameFlowStep enterSplashStep,
            PlaySplashEnterGameFlowStep playSplashEnterStep,
            InitializeCoreGameFlowStep initializeCoreStep,
            EnterLoadingGameFlowStep enterLoadingStep,
            InitializeGameGameFlowStep initializeGameStep,
            LoadSceneGameFlowStep loadMenuSceneStep,
            LoadingGameFlowPhaseScope loadingPhaseScope,
            EnterMenuGameFlowStep enterMenuStep,
            GameStartupConfig startup,
            SplashConfig splash,
            LoadingConfig loading,
            TransitionConfig transition,
            GameSettingsDefaults settings)
        {
            ConfigureGameScene(
                splashScene,
                "splash",
                SplashAddress,
                false,
                false);

            ConfigureGameScene(
                loadingScene,
                "loading",
                LoadingAddress,
                false,
                false);

            ConfigureGameScene(
                menuScene,
                "menu",
                MenuAddress,
                false,
                false);

            ConfigureGameScene(
                persistentScene,
                "persistent",
                PersistentAddress,
                true,
                true);

            ConfigureSceneCatalog(
                sceneCatalog,
                splashScene,
                loadingScene,
                menuScene,
                persistentScene);

            ConfigureSceneFlowSteps(
                enterSplashStep,
                enterLoadingStep,
                loadMenuSceneStep,
                enterMenuStep,
                splashScene,
                loadingScene,
                menuScene);

            ConfigureGameFlowPipeline(
                flowPipelineConfig,
                enterSplashStep,
                playSplashEnterStep,
                initializeCoreStep,
                enterLoadingStep,
                initializeGameStep,
                loadMenuSceneStep,
                loadingPhaseScope,
                enterMenuStep);

            Edit(startup, serializedObject =>
            {
                Set(serializedObject, "settingsSaveKey", "settings");
                Set(serializedObject, "loadSettingsOrder", 0);
                Set(serializedObject, "loadStartupScenesOrder", 100);
            });

            Edit(splash, serializedObject =>
                Set(serializedObject, "minimumDisplayDuration", 1.25f));

            Edit(loading, serializedObject =>
                Set(serializedObject, "minimumDisplayDuration", 0.5f));

            Edit(transition, serializedObject =>
            {
                Set(serializedObject, "startCovered", false);
                Set(serializedObject, "coverDuration", 0.25f);
                Set(serializedObject, "revealDuration", 0.35f);
            });

            Edit(settings, serializedObject =>
            {
                Set(serializedObject, "masterVolume", 1f);
                Set(serializedObject, "musicVolume", 1f);
                Set(serializedObject, "soundVolume", 1f);
                Set(serializedObject, "vibrationEnabled", true);
                Set(serializedObject, "languageCode", "en");
            });
        }

        private static void ConfigureSceneCatalog(
            SceneCatalog sceneCatalog,
            params GameScene[] scenes)
        {
            Edit(sceneCatalog, serializedObject =>
                SetArray(serializedObject, "scenes", scenes));
        }

        private static void ConfigureGameScene(
            GameScene scene,
            string id,
            string address,
            bool persistent,
            bool loadAtStartup)
        {
            Edit(scene, serializedObject =>
            {
                Set(serializedObject, "id", id);
                Set(serializedObject, "address", address);
                Set(serializedObject, "persistent", persistent);
                Set(serializedObject, "loadAtStartup", loadAtStartup);
            });
        }

        private static void ConfigureSceneFlowSteps(
            EnterSplashGameFlowStep enterSplashStep,
            EnterLoadingGameFlowStep enterLoadingStep,
            LoadSceneGameFlowStep loadMenuSceneStep,
            EnterMenuGameFlowStep enterMenuStep,
            GameScene splashScene,
            GameScene loadingScene,
            GameScene menuScene)
        {
            Edit(enterSplashStep, serializedObject =>
                Set(serializedObject, "splashScene", splashScene));

            Edit(enterLoadingStep, serializedObject =>
            {
                Set(serializedObject, "splashScene", splashScene);
                Set(serializedObject, "loadingScene", loadingScene);
            });

            Edit(loadMenuSceneStep, serializedObject =>
            {
                Set(serializedObject, "scene", menuScene);
                Set(serializedObject, "activateOnLoad", false);
                Set(serializedObject, "setAsActiveScene", false);
            });

            Edit(enterMenuStep, serializedObject =>
            {
                Set(serializedObject, "loadingScene", loadingScene);
                Set(serializedObject, "menuScene", menuScene);
            });
        }

        private static void ConfigureGameFlowPipeline(
            GameFlowPipelineConfig pipelineConfig,
            EnterSplashGameFlowStep enterSplashStep,
            PlaySplashEnterGameFlowStep playSplashEnterStep,
            InitializeCoreGameFlowStep initializeCoreStep,
            EnterLoadingGameFlowStep enterLoadingStep,
            InitializeGameGameFlowStep initializeGameStep,
            LoadSceneGameFlowStep loadMenuSceneStep,
            LoadingGameFlowPhaseScope loadingPhaseScope,
            EnterMenuGameFlowStep enterMenuStep)
        {
            Edit(pipelineConfig, serializedObject =>
            {
                SerializedProperty phases =
                    Get(serializedObject, "phases");

                phases.arraySize = 5;

                SetGameFlowPhase(
                    phases.GetArrayElementAtIndex(0),
                    "Splash",
                    GameFlowExecutionMode.Sequential,
                    null,
                    enterSplashStep,
                    playSplashEnterStep);

                SetGameFlowPhase(
                    phases.GetArrayElementAtIndex(1),
                    "Core Startup",
                    GameFlowExecutionMode.Sequential,
                    null,
                    initializeCoreStep);

                SetGameFlowPhase(
                    phases.GetArrayElementAtIndex(2),
                    "Enter Loading",
                    GameFlowExecutionMode.Sequential,
                    null,
                    enterLoadingStep);

                SetGameFlowPhase(
                    phases.GetArrayElementAtIndex(3),
                    "Loading Work",
                    GameFlowExecutionMode.Sequential,
                    loadingPhaseScope,
                    initializeGameStep,
                    loadMenuSceneStep);

                SetGameFlowPhase(
                    phases.GetArrayElementAtIndex(4),
                    "Enter Menu",
                    GameFlowExecutionMode.Sequential,
                    null,
                    enterMenuStep);
            });
        }

        private static void SetGameFlowPhase(
            SerializedProperty phase,
            string phaseName,
            GameFlowExecutionMode executionMode,
            GameFlowPhaseScope scope,
            params GameFlowStep[] steps)
        {
            phase.FindPropertyRelative("name").stringValue = phaseName;
            phase.FindPropertyRelative("executionMode").enumValueIndex =
                (int)executionMode;

            phase.FindPropertyRelative("scope").objectReferenceValue =
                scope;

            SerializedProperty serializedSteps =
                phase.FindPropertyRelative("steps");

            serializedSteps.arraySize = steps.Length;

            for (int index = 0;
                 index < steps.Length;
                 index++)
            {
                serializedSteps
                    .GetArrayElementAtIndex(index)
                    .objectReferenceValue = steps[index];
            }
        }

        private static void CreateBootstrapScene(
            SceneCatalog sceneCatalog,
            GameFlowPipelineConfig flowPipelineConfig,
            GameStartupConfig startup,
            SplashConfig splash,
            LoadingConfig loading,
            TransitionConfig transition,
            GameSettingsDefaults settings)
        {
            UnityScene scene = NewScene();

            GameObject application =
                new GameObject("Application");

            SceneFeatureInstaller sceneInstaller =
                application.AddComponent<SceneFeatureInstaller>();

            application.AddComponent<
                CoreInfrastructureFeatureInstaller>();

            SaveFeatureInstaller saveInstaller =
                application.AddComponent<SaveFeatureInstaller>();

            SettingsFeatureInstaller settingsInstaller =
                application.AddComponent<SettingsFeatureInstaller>();

            StartupFeatureInstaller startupInstaller =
                application.AddComponent<StartupFeatureInstaller>();

            SplashFeatureInstaller splashInstaller =
                application.AddComponent<SplashFeatureInstaller>();

            LoadingFeatureInstaller loadingInstaller =
                application.AddComponent<LoadingFeatureInstaller>();

            TransitionFeatureInstaller transitionInstaller =
                application.AddComponent<TransitionFeatureInstaller>();

            GameFlowFeatureInstaller flowInstaller =
                application.AddComponent<GameFlowFeatureInstaller>();

            application.AddComponent<GameFlowRunner>();

            UnityApplicationBootstrap bootstrap =
                application.AddComponent<UnityApplicationBootstrap>();

            CreatePersistentCamera(
                application.transform);

            UnityTransitionView transitionView =
                CreateTransitionView(
                    application.transform);

            Edit(sceneInstaller, serializedObject =>
                Set(serializedObject, "sceneCatalog", sceneCatalog));

            Edit(saveInstaller, serializedObject =>
                Set(serializedObject, "saveDirectoryName", "Saves"));

            Edit(settingsInstaller, serializedObject =>
                Set(serializedObject, "settingsDefaults", settings));

            Edit(startupInstaller, serializedObject =>
                Set(serializedObject, "startupConfig", startup));

            Edit(splashInstaller, serializedObject =>
                Set(serializedObject, "splashConfig", splash));

            Edit(loadingInstaller, serializedObject =>
                Set(serializedObject, "loadingConfig", loading));

            Edit(transitionInstaller, serializedObject =>
            {
                Set(serializedObject, "transitionConfig", transition);
                Set(serializedObject, "transitionView", transitionView);
            });

            Edit(flowInstaller, serializedObject =>
                Set(
                    serializedObject,
                    "pipelineConfig",
                    flowPipelineConfig));

            ConfigureSetupContributors(application);

            Edit(bootstrap, serializedObject =>
            {
                Set(serializedObject, "dontDestroyOnLoad", true);
                Set(serializedObject, "applicationRoot", application.transform);
            });

            SaveScene(scene, BootstrapScenePath);
        }

        private static void ConfigureSetupContributors(
            GameObject application)
        {
            List<IGameProjectSetupContributor> contributors =
                new List<IGameProjectSetupContributor>();

            foreach (Type contributorType in
                     TypeCache.GetTypesDerivedFrom<
                         IGameProjectSetupContributor>())
            {
                if (contributorType.IsAbstract ||
                    contributorType.IsInterface)
                {
                    continue;
                }

                if (!(Activator.CreateInstance(contributorType) is
                        IGameProjectSetupContributor contributor))
                {
                    throw new InvalidOperationException(
                        $"Unable to create project setup contributor " +
                        $"'{contributorType.FullName}'.");
                }

                contributors.Add(contributor);
            }

            contributors.Sort(
                (left, right) =>
                {
                    int orderComparison =
                        left.Order.CompareTo(right.Order);

                    return orderComparison != 0
                        ? orderComparison
                        : string.Compare(
                            left.GetType().FullName,
                            right.GetType().FullName,
                            StringComparison.Ordinal);
                });

            GameProjectSetupContext context =
                new GameProjectSetupContext(application);

            for (int index = 0;
                 index < contributors.Count;
                 index++)
            {
                contributors[index].Configure(context);
            }
        }

        private static void CreateSplashScene(
            TMP_FontAsset font)
        {
            UnityScene scene = NewScene();

            UnitySceneRoot sceneRoot =
                CreateSceneRoot("SplashSceneRoot");

            ViewRoot viewRoot =
                CreateViewRoot(sceneRoot.transform);

            GameObject canvasObject =
                CreateCanvas(
                    "SplashCanvas",
                    viewRoot.transform,
                    100);

            CanvasGroup canvasGroup =
                canvasObject.GetComponent<CanvasGroup>();

            Image background =
                CreateImage(
                    "Background",
                    canvasObject.transform,
                    new Color(0.035f, 0.055f, 0.11f, 1f));

            Stretch(background.rectTransform);

            Image icon =
                CreateImage(
                    "Icon",
                    canvasObject.transform,
                    new Color(0.2f, 0.75f, 1f, 1f));

            Anchor(icon.rectTransform, new Vector2(0f, 55f), new Vector2(120f, 120f));

            TextMeshProUGUI title =
                CreateText(
                    "Title",
                    canvasObject.transform,
                    font,
                    "UNITY ARCHITECT",
                    42f);

            Anchor(title.rectTransform, new Vector2(0f, -65f), new Vector2(700f, 100f));

            SplashView view =
                canvasObject.AddComponent<SplashView>();

            Edit(view, serializedObject =>
            {
                Set(serializedObject, "canvasGroup", canvasGroup);
                Set(serializedObject, "iconImage", icon);
                Set(serializedObject, "nameText", title);
                Set(serializedObject, "iconTransform", icon.rectTransform);
                Set(serializedObject, "nameTransform", title.rectTransform);
                Set(serializedObject, "backgroundEnterDuration", 0.3f);
                Set(serializedObject, "iconEnterDuration", 0.45f);
                Set(serializedObject, "nameEnterDuration", 0.35f);
                Set(serializedObject, "iconEnterDelay", 0.05f);
                Set(serializedObject, "nameEnterDelay", 0.2f);
                Set(serializedObject, "iconStartScale", 0.65f);
                Set(serializedObject, "nameStartScale", 0.9f);
                Set(serializedObject, "backgroundExitDuration", 0.25f);
                Set(serializedObject, "iconExitDuration", 0.2f);
                Set(serializedObject, "nameExitDuration", 0.2f);
                Set(serializedObject, "iconExitDelay", 0f);
                Set(serializedObject, "nameExitDelay", 0.05f);
                Set(serializedObject, "iconExitScale", 1.15f);
                Set(serializedObject, "nameExitScale", 0.95f);
            });

            SplashPresenterBinder binder =
                viewRoot.gameObject.AddComponent<SplashPresenterBinder>();

            Edit(binder, serializedObject =>
                Set(serializedObject, "view", view));

            ConnectSceneRoot(sceneRoot, viewRoot, binder);
            SaveScene(scene, SplashScenePath);
        }

        private static void CreateLoadingScene(
            TMP_FontAsset font)
        {
            UnityScene scene = NewScene();

            UnitySceneRoot sceneRoot =
                CreateSceneRoot("LoadingSceneRoot");

            ViewRoot viewRoot =
                CreateViewRoot(sceneRoot.transform);

            GameObject canvasObject =
                CreateCanvas(
                    "LoadingCanvas",
                    viewRoot.transform,
                    200);

            CanvasGroup canvasGroup =
                canvasObject.GetComponent<CanvasGroup>();

            Image background =
                CreateImage(
                    "Background",
                    canvasObject.transform,
                    new Color(0.025f, 0.035f, 0.07f, 1f));

            Stretch(background.rectTransform);

            Image indicator =
                CreateImage(
                    "Indicator",
                    canvasObject.transform,
                    new Color(0.2f, 0.75f, 1f, 1f));

            Anchor(indicator.rectTransform, new Vector2(0f, 35f), new Vector2(76f, 76f));

            TextMeshProUGUI message =
                CreateText(
                    "Message",
                    canvasObject.transform,
                    font,
                    "Loading...",
                    28f);

            Anchor(message.rectTransform, new Vector2(0f, -60f), new Vector2(500f, 70f));

            LoadingView view =
                canvasObject.AddComponent<LoadingView>();

            Edit(view, serializedObject =>
            {
                Set(serializedObject, "canvasGroup", canvasGroup);
                Set(serializedObject, "indicatorTransform", indicator.rectTransform);
                Set(serializedObject, "indicatorImage", indicator);
                Set(serializedObject, "messageText", message);
                Set(serializedObject, "loadingMessage", "Loading...");
                Set(serializedObject, "showDuration", 0.2f);
                Set(serializedObject, "hideDuration", 0.2f);
                Set(serializedObject, "rotationSpeed", 180f);
            });

            LoadingPresenterBinder binder =
                viewRoot.gameObject.AddComponent<LoadingPresenterBinder>();

            Edit(binder, serializedObject =>
                Set(serializedObject, "view", view));

            ConnectSceneRoot(sceneRoot, viewRoot, binder);
            SaveScene(scene, LoadingScenePath);
        }

        private static void CreateMenuScene(
            TMP_FontAsset font)
        {
            UnityScene scene = NewScene();

            UnitySceneRoot sceneRoot =
                CreateSceneRoot("MenuSceneRoot");

            SetEmptyArray(sceneRoot, "viewRoots");

            GameObject canvasObject =
                CreateCanvas(
                    "MenuCanvas",
                    sceneRoot.transform,
                    0);

            TextMeshProUGUI title =
                CreateText(
                    "Title",
                    canvasObject.transform,
                    font,
                    "MAIN MENU",
                    52f);

            Anchor(title.rectTransform, Vector2.zero, new Vector2(700f, 120f));

            SaveScene(scene, MenuScenePath);
        }

        private static void CreatePersistentScene()
        {
            UnityScene scene = NewScene();

            UnitySceneRoot sceneRoot =
                CreateSceneRoot("PersistentSceneRoot");

            GameObject servicesObject =
                new GameObject("PersistentServices");

            servicesObject.transform.SetParent(
                sceneRoot.transform,
                false);

            servicesObject.AddComponent<
                UnitySharedSceneServiceScope>();

            GameObject audioObject =
                new GameObject("AudioService");

            audioObject.transform.SetParent(
                servicesObject.transform,
                false);

            UnityAudioHost audioHost =
                audioObject.AddComponent<UnityAudioHost>();

            AudioServiceInstaller audioInstaller =
                audioObject.AddComponent<AudioServiceInstaller>();

            Edit(audioInstaller, serializedObject =>
                Set(serializedObject, "host", audioHost));

            SetEmptyArray(sceneRoot, "viewRoots");

            SaveScene(scene, PersistentScenePath);
        }

        private static UnitySceneRoot CreateSceneRoot(
            string name)
        {
            UnitySceneRoot sceneRoot =
                new GameObject(name)
                .AddComponent<UnitySceneRoot>();

            Edit(sceneRoot, serializedObject =>
                SetArray(serializedObject, "viewRoots"));

            return sceneRoot;
        }

        private static ViewRoot CreateViewRoot(
            Transform parent)
        {
            GameObject viewRootObject =
                new GameObject("ViewRoot");

            viewRootObject.transform.SetParent(
                parent,
                false);

            return viewRootObject.AddComponent<ViewRoot>();
        }

        private static void ConnectSceneRoot(
            UnitySceneRoot sceneRoot,
            ViewRoot viewRoot,
            PresenterBinder binder)
        {
            Edit(sceneRoot, serializedObject =>
                SetArray(serializedObject, "viewRoots", viewRoot));

            Edit(viewRoot, serializedObject =>
                SetArray(serializedObject, "binders", binder));
        }

        private static void CreatePersistentCamera(
            Transform parent)
        {
            GameObject cameraObject =
                new GameObject("Main Camera");

            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(parent, false);
            cameraObject.transform.localPosition =
                new Vector3(0f, 0f, -10f);

            Camera camera =
                cameraObject.AddComponent<Camera>();

            camera.orthographic = true;
            camera.orthographicSize = 5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor =
                new Color(0.02f, 0.03f, 0.06f, 1f);

            cameraObject.AddComponent<AudioListener>();
        }

        private static UnityTransitionView CreateTransitionView(
            Transform parent)
        {
            GameObject canvasObject =
                CreateCanvas(
                    "TransitionCanvas",
                    parent,
                    short.MaxValue);

            CanvasGroup canvasGroup =
                canvasObject.GetComponent<CanvasGroup>();

            Image overlay =
                CreateImage(
                    "Overlay",
                    canvasObject.transform,
                    Color.black);

            Stretch(overlay.rectTransform);

            UnityTransitionView view =
                canvasObject.AddComponent<UnityTransitionView>();

            Edit(view, serializedObject =>
                Set(serializedObject, "canvasGroup", canvasGroup));

            return view;
        }

        private static GameObject CreateCanvas(
            string name,
            Transform parent,
            int sortingOrder)
        {
            GameObject canvasObject =
                new GameObject(
                    name,
                    typeof(RectTransform),
                    typeof(Canvas),
                    typeof(CanvasScaler),
                    typeof(GraphicRaycaster),
                    typeof(CanvasGroup));

            canvasObject.transform.SetParent(parent, false);

            Canvas canvas =
                canvasObject.GetComponent<Canvas>();

            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = sortingOrder;

            CanvasScaler scaler =
                canvasObject.GetComponent<CanvasScaler>();

            scaler.uiScaleMode =
                CanvasScaler.ScaleMode.ScaleWithScreenSize;

            scaler.referenceResolution =
                new Vector2(1920f, 1080f);

            scaler.matchWidthOrHeight = 0.5f;

            return canvasObject;
        }

        private static Image CreateImage(
            string name,
            Transform parent,
            Color color)
        {
            GameObject imageObject =
                new GameObject(
                    name,
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(Image));

            imageObject.transform.SetParent(parent, false);

            Image image =
                imageObject.GetComponent<Image>();

            image.color = color;
            image.raycastTarget = false;

            return image;
        }

        private static TextMeshProUGUI CreateText(
            string name,
            Transform parent,
            TMP_FontAsset font,
            string content,
            float size)
        {
            GameObject textObject =
                new GameObject(
                    name,
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(TextMeshProUGUI));

            textObject.transform.SetParent(parent, false);

            TextMeshProUGUI text =
                textObject.GetComponent<TextMeshProUGUI>();

            text.font = font;
            text.text = content;
            text.fontSize = size;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white;
            text.raycastTarget = false;

            return text;
        }

        private static void Anchor(
            RectTransform target,
            Vector2 position,
            Vector2 size)
        {
            target.anchorMin = new Vector2(0.5f, 0.5f);
            target.anchorMax = new Vector2(0.5f, 0.5f);
            target.pivot = new Vector2(0.5f, 0.5f);
            target.anchoredPosition = position;
            target.sizeDelta = size;
        }

        private static void Stretch(
            RectTransform target)
        {
            target.anchorMin = Vector2.zero;
            target.anchorMax = Vector2.one;
            target.offsetMin = Vector2.zero;
            target.offsetMax = Vector2.zero;
        }

        private static UnityScene NewScene()
        {
            return EditorSceneManager.NewScene(
                NewSceneSetup.EmptyScene,
                NewSceneMode.Single);
        }

        private static void SaveScene(
            UnityScene scene,
            string path)
        {
            if (!EditorSceneManager.SaveScene(scene, path))
            {
                throw new InvalidOperationException(
                    $"Unity failed to save scene '{path}'.");
            }
        }

        private static void ConfigureAddressables()
        {
            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject
                    .GetSettings(true);

            if (settings == null ||
                settings.DefaultGroup == null)
            {
                throw new InvalidOperationException(
                    "Unable to create default Addressables settings.");
            }

            AddAddressableScene(
                settings,
                SplashScenePath,
                SplashAddress);

            AddAddressableScene(
                settings,
                LoadingScenePath,
                LoadingAddress);

            AddAddressableScene(
                settings,
                MenuScenePath,
                MenuAddress);

            AddAddressableScene(
                settings,
                PersistentScenePath,
                PersistentAddress);

            EditorUtility.SetDirty(settings);
        }

        private static void AddAddressableScene(
            AddressableAssetSettings settings,
            string scenePath,
            string address)
        {
            string guid =
                AssetDatabase.AssetPathToGUID(scenePath);

            if (string.IsNullOrWhiteSpace(guid))
            {
                throw new InvalidOperationException(
                    $"Scene '{scenePath}' does not have an asset GUID.");
            }

            AddressableAssetEntry entry =
                settings.CreateOrMoveEntry(
                    guid,
                    settings.DefaultGroup);

            entry.SetAddress(address);
        }

        private static void ConfigureBuildSettings()
        {
            EditorBuildSettings.scenes =
                new[]
                {
                    new EditorBuildSettingsScene(
                        BootstrapScenePath,
                        true)
                };
        }

        private static TAsset GetOrCreateAsset<TAsset>(
            string path)
            where TAsset : ScriptableObject
        {
            TAsset asset =
                AssetDatabase.LoadAssetAtPath<TAsset>(path);

            if (asset != null)
            {
                return asset;
            }

            if (AssetDatabase.LoadMainAssetAtPath(path) != null)
            {
                throw new InvalidOperationException(
                    $"Asset path '{path}' is occupied by an incompatible asset.");
            }

            asset = ScriptableObject.CreateInstance<TAsset>();
            AssetDatabase.CreateAsset(asset, path);

            return asset;
        }

        private static TAsset GetOrCreateSubAsset<TAsset>(
            ScriptableObject owner,
            string assetName)
            where TAsset : ScriptableObject
        {
            if (owner == null)
            {
                throw new ArgumentNullException(nameof(owner));
            }

            string ownerPath =
                AssetDatabase.GetAssetPath(owner);

            if (string.IsNullOrWhiteSpace(ownerPath))
            {
                throw new InvalidOperationException(
                    $"Owner '{owner.name}' must be saved before adding sub-assets.");
            }

            UnityEngine.Object[] assets =
                AssetDatabase.LoadAllAssetsAtPath(ownerPath);

            for (int index = 0;
                 index < assets.Length;
                 index++)
            {
                if (assets[index] is TAsset typedAsset &&
                    string.Equals(
                        typedAsset.name,
                        assetName,
                        StringComparison.Ordinal))
                {
                    return typedAsset;
                }
            }

            TAsset asset =
                ScriptableObject.CreateInstance<TAsset>();

            asset.name = assetName;
            asset.hideFlags = HideFlags.HideInHierarchy;

            AssetDatabase.AddObjectToAsset(asset, owner);
            EditorUtility.SetDirty(owner);

            return asset;
        }

        private static TAsset LoadRequiredAsset<TAsset>(
            string path)
            where TAsset : UnityEngine.Object
        {
            TAsset asset =
                AssetDatabase.LoadAssetAtPath<TAsset>(path);

            return asset != null
                ? asset
                : throw new InvalidOperationException(
                    $"Required asset '{path}' could not be loaded after import.");
        }

        private static void EnsureFolder(
            string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent =
                Path.GetDirectoryName(path)
                    ?.Replace('\\', '/');

            string folderName =
                Path.GetFileName(path);

            if (string.IsNullOrWhiteSpace(parent) ||
                string.IsNullOrWhiteSpace(folderName))
            {
                throw new InvalidOperationException(
                    $"Invalid asset folder path '{path}'.");
            }

            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, folderName);
        }

        private static void SetEmptyArray(
            UnityEngine.Object target,
            string propertyName)
        {
            Edit(target, serializedObject =>
                SetArray(serializedObject, propertyName));
        }

        private static void Edit(
            UnityEngine.Object target,
            Action<SerializedObject> action)
        {
            SerializedObject serializedObject =
                new SerializedObject(target);

            action(serializedObject);
            serializedObject.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }

        private static SerializedProperty Get(
            SerializedObject serializedObject,
            string propertyName)
        {
            return serializedObject.FindProperty(propertyName)
                   ?? throw new InvalidOperationException(
                       $"Serialized property '{propertyName}' was not found on " +
                       $"'{serializedObject.targetObject.GetType().FullName}'.");
        }

        private static void Set(
            SerializedObject serializedObject,
            string propertyName,
            UnityEngine.Object value)
        {
            Get(serializedObject, propertyName)
                .objectReferenceValue = value;
        }

        private static void Set(
            SerializedObject serializedObject,
            string propertyName,
            string value)
        {
            Get(serializedObject, propertyName)
                .stringValue = value;
        }

        private static void Set(
            SerializedObject serializedObject,
            string propertyName,
            float value)
        {
            Get(serializedObject, propertyName)
                .floatValue = value;
        }

        private static void Set(
            SerializedObject serializedObject,
            string propertyName,
            int value)
        {
            Get(serializedObject, propertyName)
                .intValue = value;
        }

        private static void Set(
            SerializedObject serializedObject,
            string propertyName,
            bool value)
        {
            Get(serializedObject, propertyName)
                .boolValue = value;
        }

        private static void SetArray(
            SerializedObject serializedObject,
            string propertyName,
            params UnityEngine.Object[] values)
        {
            SerializedProperty property =
                Get(serializedObject, propertyName);

            property.arraySize = values.Length;

            for (int index = 0;
                 index < values.Length;
                 index++)
            {
                property
                    .GetArrayElementAtIndex(index)
                    .objectReferenceValue = values[index];
            }
        }
    }
}
