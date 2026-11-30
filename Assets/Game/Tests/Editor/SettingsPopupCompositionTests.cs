using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using Game.Settings;
using Game.Persistent;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Platforms.Unity.Presentation;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Platforms.Unity.UGUI.Presentation;
using UnityArchitect.Platforms.Unity.UINavigation;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.LocalNotifications;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Presentation;
using UnityArchitect.Systems.Quality;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Save;
using UnityArchitect.Systems.Scene;
using UnityArchitect.Systems.UINavigation;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace Game.Tests
{
    public sealed class SettingsPopupCompositionTests
    {
        private const string MenuScenePath =
            "Assets/Game/Scenes/Application/Menu.unity";
        private const string PopupPath =
            "Assets/Game/Presentation/Prefabs/Popups/Settings/SettingsPopup.prefab";
        private const string CatalogPath =
            "Assets/Game/Configs/Presentation/" +
            "MenuUINavigationCatalog.asset";
        private const string AddressableGroupPath =
            "Assets/AddressableAssetsData/AssetGroups/" +
            "Menu.asset";
        private const string ActionButtonPath =
            "Assets/Game/Presentation/Prefabs/Controls/ActionButton.prefab";
        private const string SliderPath =
            "Assets/Game/Presentation/Prefabs/Controls/Slider.prefab";
        private const string SwitchPath =
            "Assets/Game/Presentation/Prefabs/Controls/Switch.prefab";
        private const string DropdownPath =
            "Assets/Game/Presentation/Prefabs/Controls/Dropdown.prefab";
        private const string LocalizedTextPath =
            "Assets/Game/Presentation/Prefabs/Text/LocalizedText.prefab";
        private const string NotificationConfigPath =
            "Assets/Game/Configs/Services/LocalNotifications/" +
            "SettingsNotificationConfig.asset";
        private const string PopupGuid =
            "0a894cd77b854058aa2552ed09e232a9";
        [Test]
        public void SettingsPopup_WhenImported_IsCompleteSharedPrefabMvpPopup()
        {
            GameObject popup = LoadPrefab(PopupPath);
            UnityUINavigationPopup navigation =
                RequireSingle<UnityUINavigationPopup>(popup);
            UnityUIFadeNavigationTransition transition =
                RequireSingle<UnityUIFadeNavigationTransition>(popup);
            UnityUIScope uiScope = RequireSingle<UnityUIScope>(popup);
            UnityUINavigationScopeLifecycleBridge bridge =
                RequireSingle<UnityUINavigationScopeLifecycleBridge>(popup);
            UnityLocalizationScope localizationScope =
                RequireSingle<UnityLocalizationScope>(popup);
            SettingsView view = RequireSingle<SettingsView>(popup);
            SettingsPresenterBinder binder =
                RequireSingle<SettingsPresenterBinder>(popup);
            NotificationSettingsView notificationView =
                RequireSingle<NotificationSettingsView>(popup);
            NotificationSettingsPresenterBinder notificationBinder =
                RequireSingle<NotificationSettingsPresenterBinder>(popup);

            Assert.That(navigation, Is.Not.Null);
            Assert.That(transition, Is.Not.Null);
            Assert.That(uiScope.gameObject, Is.SameAs(popup));
            Assert.That(bridge.gameObject, Is.SameAs(popup));
            Assert.That(
                view.gameObject.name,
                Is.EqualTo("View"));
            Assert.That(
                binder.transform.parent.name,
                Is.EqualTo("MvpScope"));
            Assert.That(binder.gameObject.name, Is.EqualTo("Presenter"));
            Assert.That(
                notificationBinder.gameObject,
                Is.SameAs(binder.gameObject));
            Assert.That(
                localizationScope.gameObject,
                Is.SameAs(view.gameObject));
            Assert.That(view.gameObject.activeSelf, Is.False);
            view.ValidateConfiguration();
            notificationView.ValidateConfiguration();
            RequireSingle<AccountSettingsView>(popup).ValidateConfiguration();
            Assert.That(RequireSingle<AccountSettingsPresenterBinder>(popup).gameObject,
                Is.SameAs(binder.gameObject));
            Assert.That(view.transform.Find("VisualRoot/Panel/AccountPanel"), Is.Not.Null);
            Assert.That(view.transform.Find("VisualRoot/Panel/Header/AccountButton"), Is.Not.Null);
            SerializedProperty registeredBinders = new SerializedObject(RequireSingle<ViewRoot>(popup))
                .FindProperty("binders");
            Assert.That(registeredBinders.arraySize, Is.EqualTo(3));
            Assert.That(registeredBinders.GetArrayElementAtIndex(2).objectReferenceValue,
                Is.SameAs(RequireSingle<AccountSettingsPresenterBinder>(popup)));
            SerializedObject serializedNotificationBinder =
                new SerializedObject(notificationBinder);
            Assert.That(
                serializedNotificationBinder
                    .FindProperty("config")
                    .objectReferenceValue,
                Is.SameAs(
                    LoadAsset<SettingsNotificationConfig>(
                        NotificationConfigPath)));

            Transform accountContent = view.transform.Find(
                "VisualRoot/Panel/AccountPanel/AccountViewport/AccountContent");
            Assert.That(accountContent.Find("Providers"), Is.Not.Null);
            Assert.That(accountContent.Find("LocalSection/LocalActions"), Is.Not.Null);
            Assert.That(accountContent.Find("CloudSection/CloudActions"), Is.Not.Null);
            Assert.That(accountContent.Find("CloudSection/LoadConfirmation/ConfirmationActions"), Is.Not.Null);
            AssertSettingsHierarchy(view.transform);

            AssertSharedRoots<UGuiActionButtonView>(
                popup,
                ActionButtonPath,
                9);
            AssertSharedRoots<UGuiSliderView>(popup, SliderPath, 3);
            AssertSharedRoots<UGuiSwitchView>(popup, SwitchPath, 2);
            AssertSharedRoots<UGuiDropdownView>(popup, DropdownPath, 1);
            AssertLocalizedTextRoots(popup, 25, 0);
        }

        [Test]
        public void SettingsCatalog_WhenImported_IsAddressableKeepAlivePopup()
        {
            UINavigationCatalog catalog =
                AssetDatabase.LoadAssetAtPath<UINavigationCatalog>(
                    CatalogPath);
            Assert.That(catalog, Is.Not.Null);
            catalog.Validate();
            Assert.That(catalog.Entries, Has.Count.EqualTo(2));

            UINavigationCatalogEntry entry = catalog.Entries.Single(
                value => value.Route == "settings");
            Assert.That(entry.Route, Is.EqualTo("settings"));
            Assert.That(
                entry.ResourceKey,
                Is.EqualTo(PopupGuid));
            Assert.That(
                entry.LoadPolicy,
                Is.EqualTo(UINavigationLoadPolicy.KeepAlive));
            Assert.That(
                entry.PreloadMode,
                Is.EqualTo(UINavigationPreloadMode.None));

            UnityEngine.Object group =
                AssetDatabase.LoadMainAssetAtPath(AddressableGroupPath);
            Assert.That(group, Is.Not.Null);
            SerializedProperty entries = new SerializedObject(group)
                .FindProperty("m_SerializeEntries");
            Assert.That(entries, Is.Not.Null);

            bool found = false;
            for (int index = 0; index < entries.arraySize; index++)
            {
                SerializedProperty item =
                    entries.GetArrayElementAtIndex(index);
                if (item.FindPropertyRelative("m_GUID").stringValue !=
                    PopupGuid)
                {
                    continue;
                }

                Assert.That(
                    item.FindPropertyRelative("m_Address").stringValue,
                    Is.EqualTo("ui/popups/settings"));
                found = true;
            }

            Assert.That(found, Is.True, "Settings popup is not Addressable.");

            GameObject popup = LoadPrefab(PopupPath);
            UnityUINavigationPopup target =
                RequireSingle<UnityUINavigationPopup>(popup);
            Type utilityType = Type.GetType(
                "UnityArchitect.Platforms.Unity.UINavigation.Editor." +
                "UINavigationCatalogEditorUtility, " +
                "UnityArchitect.Platforms.Unity.UINavigation.Editor",
                true);
            // Owner lookup is intentionally cache-only; prepare the catalog snapshot before asserting its contents.
            utilityType.GetMethod("GetPopupOptions", BindingFlags.Public | BindingFlags.Static)
                .Invoke(null, new object[] { target.GetType() });
            MethodInfo getOwners = utilityType.GetMethod(
                "GetPopupOwners",
                BindingFlags.Public | BindingFlags.Static);
            Array owners = (Array)getOwners.Invoke(
                null,
                new object[] { target });

            Assert.That(
                owners,
                Has.Length.EqualTo(1),
                "The popup inspector must resolve its catalog owner.");
        }

        [Test]
        public async Task MenuFlow_WhenSettingsCycles_ReusesAndCleansPopup()
        {
            UnityScene scene =
                EditorSceneManager.OpenPreviewScene(MenuScenePath);
            GameSettingsDefaults defaults = CreateDefaults();
            GameLoginProviderConfig accountConfig = GamePlayerAccountServiceTests.CreateConfig();
            GamePlayerAccountServiceTests.FakeAuthentication authentication =
                new GamePlayerAccountServiceTests.FakeAuthentication();
            GamePlayerAccountService accounts = new GamePlayerAccountService(authentication,
                () => Task.CompletedTask, () => string.Empty, token => Task.FromResult(true),
                accountConfig, GamePlayerAccountServiceTests.CreateCatalog(), "editor");
            accounts.Start();
            IApplication application = null;
            UnitySceneRoot root = null;
            RecordingUnityResourceService resources =
                new RecordingUnityResourceService();

            try
            {
                root = FindSingle<UnitySceneRoot>(scene);
                UnityLocalSceneServiceScope scope =
                    FindSingle<UnityLocalSceneServiceScope>(scene);
                GameSettings settings = new GameSettings(defaults);
                ApplicationBuilder builder = new ApplicationBuilder();
                builder.Services.AddSingleton<IInputSource>(
                    new TestInputSource());
                builder.Modules.Add(new InputModule());
                builder.Modules.Add(new SceneModule(new SceneRegistry()));
                builder.Modules.Add(new UnitySceneModule());
                builder.Services.AddLocalization(
                    new[] { CreateLocalizationTable() },
                    "en");
                builder.Services.AddSingleton(settings);
                builder.Services.AddSingleton(accounts);
                builder.Services.AddSingleton<IGameSettingsPersistence>(
                    new ReadyPersistence());
                builder.Services.AddSingleton<IQualityService>(
                    new ReadyQualityService());
                builder.Services.AddSingleton<ILocalNotificationService>(
                    new ReadyLocalNotificationService());
                builder.Services.AddSingleton<ILogService>(
                    new NoopLogService());
                builder.Services.AddSingleton<IApplicationRouteNavigator>(
                    new NoopRouteNavigator());
                builder.Services.AddSingleton<IUiSensoryFeedbackService>(
                    new NoopSensoryFeedbackService());
                builder.Services.AddSingleton<IUnityResourceService>(
                    resources);
                builder.Services.AddSingleton<IResourceService>(
                    new NoopResourceService());
                application = builder.Build();

                await root.InitializeAsync(application.Services);
                await root.EnterAsync();

                IServiceProvider sceneProvider = GetSceneProvider(scope);
                IUIPopupService popups =
                    sceneProvider.GetRequiredService<IUIPopupService>();

                await popups.PresentAsync(
                    new UINavigationRequest("settings"));

                Assert.That(resources.InstantiateCount, Is.EqualTo(1));
                GameObject firstInstance = resources.LastInstance;
                Assert.That(firstInstance, Is.Not.Null);
                Assert.That(
                    firstInstance.transform.parent.name,
                    Is.EqualTo("PopupRoot"));
                Assert.That(
                    firstInstance.transform
                        .Find("View")
                        .gameObject.activeSelf,
                    Is.True);
                Assert.That(
                    firstInstance.GetComponent<UnityUIScope>().IsEntered,
                    Is.True);
                firstInstance
                    .GetComponentInChildren<SettingsView>(true)
                    .ValidateConfiguration();
                firstInstance
                    .GetComponentInChildren<NotificationSettingsView>(true)
                    .ValidateConfiguration();

                AccountSettingsView accountView = firstInstance.GetComponentInChildren<AccountSettingsView>(true);
                accountView.ValidateConfiguration();
                Transform accountPanel = accountView.transform.Find("VisualRoot/Panel/AccountPanel");
                // Edit Mode does not deliver ordinary MonoBehaviour activation callbacks.
                // Simulate that boundary explicitly; real pointer/lifecycle acceptance stays in the Play Mode fixture.
                InvokeEditModeEnable(accountView);
                Button accountButton = accountView.transform.Find("VisualRoot/Panel/Header/AccountButton")
                    .GetComponent<Button>();
                InvokeEditModeEnable(accountButton.GetComponent<UGuiActionButtonView>());
                accountButton.onClick.Invoke();
                Assert.That(accountPanel.gameObject.activeSelf, Is.True);
                Transform providerRows = accountPanel.Find("AccountViewport/AccountContent/Providers");
                Assert.That(providerRows.childCount, Is.EqualTo(1));
                InvokeEditModeEnable(providerRows.GetChild(0).GetComponent<UGuiActionButtonView>());
                providerRows.GetChild(0).GetComponent<Button>().onClick.Invoke();
                Assert.That(authentication.SignIns, Is.EqualTo(1));
                Assert.That(accounts.Capture().Session.SubjectId, Is.EqualTo("A"));
                Assert.That(providerRows.GetChild(0).gameObject.activeSelf, Is.False);
                InvokeEditModeEnable(accountPanel.Find("AccountBackButton").GetComponent<UGuiActionButtonView>());
                accountPanel.Find("AccountBackButton").GetComponent<Button>().onClick.Invoke();
                Assert.That(accountPanel.gameObject.activeSelf, Is.False);

                Assert.That(await popups.DismissAsync(), Is.True);
                Assert.That(resources.ReleaseCount, Is.Zero);
                Assert.That(
                    firstInstance.transform
                        .Find("View")
                        .gameObject.activeSelf,
                    Is.False);

                await popups.PresentAsync(
                    new UINavigationRequest("settings"));

                Assert.That(resources.InstantiateCount, Is.EqualTo(1));
                Assert.That(resources.LastInstance, Is.SameAs(firstInstance));
                Assert.That(await popups.DismissAsync(), Is.True);

                await root.ShutdownAsync();
                root = null;

                Assert.That(resources.ReleaseCount, Is.EqualTo(1));
                Assert.That(resources.LastInstance, Is.Null);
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

                await accounts.ShutdownAsync();
                UnityEngine.Object.DestroyImmediate(accountConfig);
                UnityEngine.Object.DestroyImmediate(defaults);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static void InvokeEditModeEnable(MonoBehaviour component)
        {
            component.GetType().GetMethod("OnEnable", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(component, null);
        }

        private static void AssertSharedRoots<TComponent>(
            GameObject root,
            string sourcePath,
            int expectedCount)
            where TComponent : Component
        {
            GameObject source = LoadPrefab(sourcePath);
            TComponent[] components =
                root.GetComponentsInChildren<TComponent>(true);
            Assert.That(components, Has.Length.EqualTo(expectedCount));

            foreach (TComponent component in components)
            {
                Assert.That(
                    PrefabUtility.GetCorrespondingObjectFromOriginalSource(
                        component.gameObject),
                    Is.SameAs(source));
            }
        }

        private static void AssertLocalizedTextRoots(
            GameObject root,
            int expectedTextCount,
            int expectedButtonCount)
        {
            GameObject textSource = LoadPrefab(LocalizedTextPath);
            GameObject buttonSource = LoadPrefab(ActionButtonPath);
            GameObject[] sourceRoots = root
                .GetComponentsInChildren<UnityLocalizedText>(true)
                .Select(component =>
                    PrefabUtility.GetCorrespondingObjectFromOriginalSource(
                        component.gameObject))
                .ToArray();

            Assert.That(
                sourceRoots.Count(source => source == textSource),
                Is.EqualTo(expectedTextCount));
            Assert.That(
                sourceRoots.Count(source => source == buttonSource),
                Is.EqualTo(expectedButtonCount));
            Assert.That(
                sourceRoots.All(source =>
                    source == textSource || source == buttonSource),
                Is.True);
        }

        private static void AssertSettingsHierarchy(Transform viewRoot)
        {
            Assert.That(
                viewRoot.Find("VisualRoot/Panel/Header/TitleText"),
                Is.Not.Null);
            Assert.That(
                viewRoot.Find("VisualRoot/Panel/Header/CloseButton"),
                Is.Not.Null);
            AssertRow(
                viewRoot,
                "VisualRoot/Panel/Content/AudioSection/MasterVolumeRow",
                "Slider");
            AssertRow(
                viewRoot,
                "VisualRoot/Panel/Content/AudioSection/MusicVolumeRow",
                "Slider");
            AssertRow(
                viewRoot,
                "VisualRoot/Panel/Content/AudioSection/SoundVolumeRow",
                "Slider");
            AssertRow(
                viewRoot,
                "VisualRoot/Panel/Content/FeedbackSection/VibrationRow",
                "Switch");
            AssertRow(
                viewRoot,
                "VisualRoot/Panel/Content/PreferencesSection/LanguageRow",
                "Dropdown");
            AssertRow(
                viewRoot,
                "VisualRoot/Panel/Content/PreferencesSection/QualityRow",
                "ValueButton");
            AssertRow(
                viewRoot,
                "VisualRoot/Panel/Content/PreferencesSection/" +
                "NotificationsRow",
                "Switch");
            Assert.That(
                viewRoot.Find(
                    "VisualRoot/Panel/Content/PreferencesSection/" +
                    "NotificationsRow/StatusText"),
                Is.Not.Null);
            Assert.That(
                viewRoot.Find("VisualRoot/Panel/Footer/SaveStatusText"),
                Is.Not.Null);
            Assert.That(
                viewRoot.Find("VisualRoot/Panel/Footer/ResetButton"),
                Is.Not.Null);
            Assert.That(
                viewRoot.Find("VisualRoot/Panel/Footer/SaveButton"),
                Is.Not.Null);
        }

        private static void AssertRow(
            Transform viewRoot,
            string path,
            string controlName)
        {
            Transform row = viewRoot.Find(path);
            Assert.That(row, Is.Not.Null, $"Missing UI row '{path}'.");
            Assert.That(row.Find("Label"), Is.Not.Null);
            Assert.That(row.Find(controlName), Is.Not.Null);
        }

        private static T RequireSingle<T>(GameObject root)
            where T : Component
        {
            T[] components = root.GetComponentsInChildren<T>(true);
            Assert.That(components, Has.Length.EqualTo(1));
            return components[0];
        }

        private static T FindSingle<T>(UnityScene scene)
            where T : Component
        {
            T[] components = scene
                .GetRootGameObjects()
                .SelectMany(value =>
                    value.GetComponentsInChildren<T>(true))
                .ToArray();
            Assert.That(components, Has.Length.EqualTo(1));
            return components[0];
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

        private static IServiceProvider GetSceneProvider(
            UnitySceneServiceScope scope)
        {
            FieldInfo field = typeof(UnitySceneServiceScope).GetField(
                "_resolver",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            IServiceProvider provider =
                field.GetValue(scope) as IServiceProvider;
            Assert.That(provider, Is.Not.Null);
            return provider;
        }

        private static GameSettingsDefaults CreateDefaults()
        {
            GameSettingsDefaults defaults =
                ScriptableObject.CreateInstance<GameSettingsDefaults>();
            SerializedObject serialized = new SerializedObject(defaults);
            serialized.FindProperty("masterVolume").floatValue = 0.8f;
            serialized.FindProperty("musicVolume").floatValue = 0.7f;
            serialized.FindProperty("soundVolume").floatValue = 0.6f;
            serialized.FindProperty("vibrationEnabled").boolValue = true;
            serialized.FindProperty("qualityPresetId").stringValue =
                "medium";
            serialized.FindProperty("languageCode").stringValue = "en";
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return defaults;
        }

        private static LocalizationTable CreateLocalizationTable()
        {
            string[] keys =
            {
                "ui.menu.title",
                "ui.menu.settings",
                "ui.settings.title",
                "ui.settings.master_volume",
                "ui.settings.music_volume",
                "ui.settings.sound_volume",
                "ui.settings.vibration",
                "ui.settings.language",
                "ui.settings.quality",
                "ui.settings.reset",
                "ui.settings.save",
                "ui.settings.close",
                "ui.settings.status.not_loaded",
                "ui.settings.status.ready",
                "ui.language.en",
                "ui.settings.quality.medium"
            };
            Dictionary<string, string> entries =
                keys.ToDictionary(key => key, key => key);
            return new LocalizationTable("en", entries);
        }

        private sealed class RecordingUnityResourceService :
            IUnityResourceService
        {
            public int InstantiateCount { get; private set; }
            public int ReleaseCount { get; private set; }
            public GameObject LastInstance { get; private set; }

            public Task<IUnityResourceInstanceHandle>
                InstantiateHandleAsync(
                    string key,
                    Transform parent = null,
                    bool instantiateInWorldSpace = false,
                    CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Assert.That(key, Is.EqualTo(PopupGuid));
                GameObject instance = UnityEngine.Object.Instantiate(
                    LoadPrefab(PopupPath),
                    parent,
                    instantiateInWorldSpace);
                instance.name = "SettingsPopup";
                SerializedObject transition = new SerializedObject(
                    instance.GetComponent<
                        UnityUIFadeNavigationTransition>());
                transition.FindProperty("enterDuration").floatValue = 0f;
                transition.FindProperty("exitDuration").floatValue = 0f;
                transition.ApplyModifiedPropertiesWithoutUndo();
                InstantiateCount++;
                LastInstance = instance;
                return Task.FromResult<IUnityResourceInstanceHandle>(
                    new RecordingInstanceHandle(this, key, instance));
            }

            public async Task<GameObject> InstantiateAsync(
                string key,
                Transform parent = null,
                bool instantiateInWorldSpace = false,
                CancellationToken cancellationToken = default)
            {
                IUnityResourceInstanceHandle handle =
                    await InstantiateHandleAsync(
                        key,
                        parent,
                        instantiateInWorldSpace,
                        cancellationToken);
                return handle.Instance;
            }

            public void ReleaseInstance(GameObject instance)
            {
                if (instance != null)
                {
                    UnityEngine.Object.DestroyImmediate(instance);
                }
            }

            private sealed class RecordingInstanceHandle :
                IUnityResourceInstanceHandle
            {
                private readonly RecordingUnityResourceService _owner;

                public string Key { get; }
                public GameObject Instance { get; private set; }
                public bool IsReleased { get; private set; }

                public RecordingInstanceHandle(
                    RecordingUnityResourceService owner,
                    string key,
                    GameObject instance)
                {
                    _owner = owner;
                    Key = key;
                    Instance = instance;
                }

                public void Release()
                {
                    if (IsReleased)
                    {
                        return;
                    }

                    IsReleased = true;
                    GameObject instance = Instance;
                    Instance = null;
                    if (instance != null)
                    {
                        UnityEngine.Object.DestroyImmediate(instance);
                    }

                    _owner.LastInstance = null;
                    _owner.ReleaseCount++;
                }

                public void Dispose()
                {
                    Release();
                }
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
                        "The Settings popup uses no asset preload."));
            }
        }

        private sealed class ReadyPersistence : IGameSettingsPersistence
        {
            public string SaveKey => "settings";
            public event Action Changed;

            public GameSettingsPersistenceState State =>
                GameSettingsPersistenceState.Ready;
            public VersionedSaveLoadStatus? LastLoadStatus =>
                VersionedSaveLoadStatus.Succeeded;
            public bool IsDirty => false;
            public bool CanWrite => true;
            public DateTimeOffset? LastSavedAtUtc => null;
            public string LastError => string.Empty;

            public Task<VersionedSaveLoadStatus> LoadAsync(
                string key,
                CancellationToken cancellationToken = default)
            {
                Changed?.Invoke();
                return Task.FromResult(
                    VersionedSaveLoadStatus.Succeeded);
            }

            public Task SaveNowAsync(
                CancellationToken cancellationToken = default)
            {
                Changed?.Invoke();
                return Task.CompletedTask;
            }

            public Task FlushAsync(
                CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }
        }

        private sealed class ReadyQualityService : IQualityService
        {
            private readonly IReadOnlyList<QualityPreset> _presets =
                new[]
                {
                    new QualityPreset("low", 30),
                    new QualityPreset("medium", 60),
                    new QualityPreset("high", 60)
                };

            public string DefaultPresetId => "medium";
            public string CurrentPresetId { get; private set; } = "medium";
            public IReadOnlyList<QualityPreset> Presets => _presets;

            public QualityApplyResult TryApply(string presetId)
            {
                CurrentPresetId = presetId;
                return QualityApplyResult.Applied;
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

        private sealed class ReadyLocalNotificationService :
            ILocalNotificationService
        {
            public LocalNotificationServiceSnapshot Current { get; } =
                new LocalNotificationServiceSnapshot(
                    LocalNotificationServiceState.Ready,
                    true,
                    LocalNotificationAuthorizationStatus.NotDetermined,
                    0);

            public event Action<LocalNotificationServiceSnapshot> Changed
            {
                add { }
                remove { }
            }

            public event Action<LocalNotificationOpened> Opened
            {
                add { }
                remove { }
            }

            public Task InitializeAsync(
                CancellationToken cancellationToken = default) =>
                Task.CompletedTask;

            public Task<LocalNotificationAuthorizationStatus>
                RefreshAuthorizationAsync(
                    CancellationToken cancellationToken = default) =>
                Task.FromResult(Current.Authorization);

            public Task<LocalNotificationAuthorizationStatus>
                RequestAuthorizationAsync(
                    CancellationToken cancellationToken = default) =>
                Task.FromResult(
                    LocalNotificationAuthorizationStatus.Granted);

            public Task<LocalNotificationOperationResult> ScheduleAsync(
                LocalNotificationRequest request,
                CancellationToken cancellationToken = default) =>
                SucceededAsync(request.Id);

            public Task<bool> IsOwnedAsync(
                string id,
                CancellationToken cancellationToken = default) =>
                Task.FromResult(false);

            public Task<LocalNotificationOperationResult> CancelAsync(
                string id,
                CancellationToken cancellationToken = default) =>
                Task.FromResult(
                    new LocalNotificationOperationResult(
                        LocalNotificationOperationStatus.NotFound,
                        id));

            public Task<LocalNotificationOperationResult> CancelGroupAsync(
                string group,
                CancellationToken cancellationToken = default) =>
                SucceededAsync(group);

            public Task<LocalNotificationOperationResult> CancelAllOwnedAsync(
                CancellationToken cancellationToken = default) =>
                SucceededAsync();

            public Task<LocalNotificationOperationResult> ClearBadgeAsync(
                CancellationToken cancellationToken = default) =>
                SucceededAsync();

            public Task<LocalNotificationOperationResult> OpenSettingsAsync(
                CancellationToken cancellationToken = default) =>
                SucceededAsync();

            private static Task<LocalNotificationOperationResult>
                SucceededAsync(string id = "") =>
                Task.FromResult(
                    new LocalNotificationOperationResult(
                        LocalNotificationOperationStatus.Succeeded,
                        id));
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
            // Mirrors the Menu map actions the scene binds: Start and the Android Back action.
            private readonly IInputAction[] _actions =
                { new TestInputAction("Start"), new TestInputAction("Back") };

            public string Id => "Menu";
            public bool IsEnabled { get; private set; }
            public IReadOnlyList<IInputAction> Actions => _actions;

            public void Enable() => IsEnabled = true;
            public void Disable() => IsEnabled = false;

            public bool ContainsAction(string actionId) =>
                TryGetAction(actionId, out _);

            public bool TryGetAction(
                string actionId,
                out IInputAction action)
            {
                action = Array.Find(
                    _actions,
                    candidate => string.Equals(candidate.Id, actionId, StringComparison.Ordinal));
                return action != null;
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
            public TestInputAction(string id) => Id = id;

            public string Id { get; }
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
