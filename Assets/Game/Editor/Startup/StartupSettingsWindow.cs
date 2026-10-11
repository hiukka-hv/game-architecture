using System;
using Game.Loading;
using Game.Splash;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Transition;

namespace Game.Editor
{
    public sealed class StartupSettingsWindow : EditorWindow
    {
        private static readonly GUIContent BootstrapSceneContent = new GUIContent(
            "Bootstrap Scene", "Select the scene that owns the startup transition overlay.");

        [SerializeField]
        private SceneAsset bootstrapScene;

        [SerializeField]
        private SplashConfig splashConfig;
        [SerializeField]
        private LoadingConfig loadingConfig;
        [SerializeField]
        private TransitionConfig transitionConfig;
        [SerializeField]
        private bool selectionInitialized;
        private SerializedObject _serializedSplash;
        private SerializedObject _serializedLoading;
        private SerializedObject _serializedTransition;
        private Color _startupBackgroundColor;
        private Vector2 _scrollPosition;
        private string _status = "Assign startup configs, then validate.";
        private MessageType _statusType = MessageType.Info;
        private string _productName;
        private Texture2D _applicationIcon;
        private string _brandingError;

        [MenuItem("Tools/Unity Architect/Startup/Startup Settings")]
        public static void Open()
        {
            StartupSettingsWindow window =
                GetWindow<StartupSettingsWindow>();
            window.titleContent = new GUIContent("Startup Settings");
            window.minSize = EditorUiMetrics.DefaultManagerMinSize;
            window.Show();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Startup Settings");
            minSize = EditorUiMetrics.DefaultManagerMinSize;
            _startupBackgroundColor =
                PlayerSettings.SplashScreen.backgroundColor;
            if (!selectionInitialized)
            {
                DiscoverMissingConfigs();
                selectionInitialized = true;
            }
            RecreateSerializedObjects();
            RefreshBrandingPreview();
            Undo.undoRedoPerformed += OnSelectionUndoRedo;
            EditorApplication.projectChanged += OnSelectionUndoRedo;
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnSelectionUndoRedo;
            EditorApplication.projectChanged -= OnSelectionUndoRedo;
            _serializedSplash?.Dispose();
            _serializedLoading?.Dispose();
            _serializedTransition?.Dispose();
            _serializedSplash = null;
            _serializedLoading = null;
            _serializedTransition = null;
        }

        private void OnFocus()
        {
            RefreshBrandingPreview();
        }

        private void RefreshBrandingPreview()
        {
            _productName = PlayerSettings.productName;
            _applicationIcon = null;
            _brandingError = null;
            try
            {
                _applicationIcon = SplashBrandingSynchronizer.ResolveIcon(
                    EditorUserBuildSettings.activeBuildTarget);
            }
            catch (Exception exception)
            {
                _brandingError = exception.Message;
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(EditorUiMetrics.OuterPadding);
            EditorUiLayout.DrawPageHeader(
                "Startup Presentation",
                "Edit the splash and loading visible durations together. " +
                "Runtime startup order remains owned by GameFlow.");

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            _scrollPosition =
                EditorGUILayout.BeginScrollView(_scrollPosition);
            DrawConfigSelectors();

            bool playing = !SettingsEditorUtility.CanEdit;
            if (playing)
            {
                EditorGUILayout.HelpBox(
                    "Asset editing is disabled during Play Mode, compilation and import.",
                    MessageType.Warning);
            }

            using (new EditorGUI.DisabledScope(playing))
            {
                DrawSplashSettings();
                DrawLoadingSettings();
                DrawTransitionSettings();
                DrawVisualHandoffSettings();
            }

            DrawCombinedSummary();
            DrawActions();
            EditorGUILayout.EndScrollView();

            if (_statusType == MessageType.Error)
            {
                EditorGUILayout.HelpBox(_status, _statusType);
            }
            else
            {
                EditorUiLayout.DrawStatus(_status);
            }
        }

        private void DrawConfigSelectors()
        {
            EditorUiLayout.DrawSectionHeader("Configuration");
            EditorGUILayout.HelpBox(
                "Find selects only unique configs. If multiple configs exist, " +
                "choose the assets used by this application explicitly.", MessageType.Info);

            SceneAsset nextBootstrapScene = (SceneAsset)EditorGUILayout.ObjectField(
                BootstrapSceneContent,
                bootstrapScene,
                typeof(SceneAsset),
                false);
            if (nextBootstrapScene != bootstrapScene)
            {
                SelectBootstrapScene(nextBootstrapScene);
            }

            if (bootstrapScene == null)
            {
                EditorGUILayout.HelpBox(
                    "Assign Bootstrap Scene before validating or applying the visual handoff. " +
                    "Find does not guess a scene from its name.", MessageType.Warning);
            }

            SplashConfig nextSplash =
                (SplashConfig)EditorGUILayout.ObjectField(
                    "Splash Config",
                    splashConfig,
                    typeof(SplashConfig),
                    false);
            LoadingConfig nextLoading =
                (LoadingConfig)EditorGUILayout.ObjectField(
                    "Loading Config",
                    loadingConfig,
                    typeof(LoadingConfig),
                    false);
            TransitionConfig nextTransition =
                (TransitionConfig)EditorGUILayout.ObjectField(
                    "Transition Config",
                    transitionConfig,
                    typeof(TransitionConfig),
                    false);

            if (nextSplash != splashConfig ||
                nextLoading != loadingConfig ||
                nextTransition != transitionConfig)
            {
                splashConfig = nextSplash;
                loadingConfig = nextLoading;
                transitionConfig = nextTransition;
                RecreateSerializedObjects();
                SetPendingStatus();
            }
        }

        private void DrawSplashSettings()
        {
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorUiLayout.DrawSectionHeader("Splash");
            if (_serializedSplash == null)
            {
                EditorGUILayout.HelpBox(
                    "Assign a SplashConfig asset.",
                    MessageType.Warning);
                return;
            }

            _serializedSplash.UpdateIfRequiredOrScript();
            SerializedProperty enabled =
                _serializedSplash.FindProperty("enabled");
            SerializedProperty duration =
                _serializedSplash.FindProperty("minimumDisplayDuration");

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(
                enabled,
                new GUIContent("Enabled"));
            EditorGUILayout.PropertyField(
                duration,
                new GUIContent("Minimum Visible Duration"));
            if (EditorGUI.EndChangeCheck())
            {
                ApplyChanges(
                    _serializedSplash,
                    splashConfig,
                    "Edit Splash Startup Settings");
            }

            EditorGUILayout.LabelField("Game Name", _productName, EditorStyles.wordWrappedLabel);
            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.ObjectField("Game Icon", _applicationIcon, typeof(Texture2D), false);
            }

            EditorGUILayout.HelpBox(
                _brandingError ?? (_applicationIcon == null
                    ? "No flat game icon is assigned. Set a Default Icon or a single-layer " +
                      "platform icon in Player Settings. Splash will show the game name only."
                    : "Name and icon come from Player Settings. The icon is synchronized before " +
                      "Play/build; layered adaptive icons use a flat platform or Default Icon."),
                _brandingError != null ? MessageType.Error :
                _applicationIcon == null ? MessageType.Warning : MessageType.Info);
            if (EditorUiLayout.CompactButton("Player Settings"))
            {
                SettingsService.OpenProjectSettings("Project/Player");
            }
        }

        private void DrawLoadingSettings()
        {
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorUiLayout.DrawSectionHeader("Loading");
            if (_serializedLoading == null)
            {
                EditorGUILayout.HelpBox(
                    "Assign a LoadingConfig asset.",
                    MessageType.Warning);
                return;
            }

            _serializedLoading.UpdateIfRequiredOrScript();
            SerializedProperty duration =
                _serializedLoading.FindProperty("minimumDisplayDuration");

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(
                duration,
                new GUIContent("Minimum Visible Duration"));
            if (EditorGUI.EndChangeCheck())
            {
                ApplyChanges(
                    _serializedLoading,
                    loadingConfig,
                    "Edit Loading Startup Settings");
            }
        }

        private void DrawTransitionSettings()
        {
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorUiLayout.DrawSectionHeader("Transition");

            if (_serializedTransition == null)
            {
                EditorGUILayout.HelpBox(
                    "Assign a TransitionConfig asset.",
                    MessageType.Warning);
                return;
            }

            _serializedTransition.UpdateIfRequiredOrScript();
            SerializedProperty startCovered =
                _serializedTransition.FindProperty("startCovered");
            SerializedProperty coverDuration =
                _serializedTransition.FindProperty("coverDuration");
            SerializedProperty revealDuration =
                _serializedTransition.FindProperty("revealDuration");

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(
                startCovered,
                new GUIContent("Start Covered"));
            EditorGUILayout.PropertyField(
                coverDuration,
                new GUIContent("Cover Duration"));
            EditorGUILayout.PropertyField(
                revealDuration,
                new GUIContent("Reveal Duration"));

            if (EditorGUI.EndChangeCheck())
            {
                ApplyChanges(
                    _serializedTransition,
                    transitionConfig,
                    "Edit Transition Startup Settings");
            }
        }

        private void DrawVisualHandoffSettings()
        {
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorUiLayout.DrawSectionHeader("Seamless Visual Handoff");
            EditorGUILayout.HelpBox(
                "Use one opaque background color for the Unity Splash and " +
                "the persistent transition overlay. This prevents a color " +
                "flash before Splash or Loading owns the screen.",
                MessageType.Info);

            _startupBackgroundColor =
                EditorGUILayout.ColorField(
                    "Startup Background",
                    _startupBackgroundColor);

            if (EditorUiLayout.PrimaryButton(
                    "Apply To Unity Splash + Bootstrap Overlay"))
            {
                ApplyVisualHandoff();
            }
        }

        private void DrawCombinedSummary()
        {
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorUiLayout.DrawSectionHeader("Combined Timing");

            if (splashConfig == null ||
                loadingConfig == null ||
                transitionConfig == null)
            {
                EditorGUILayout.HelpBox(
                    "Assign all configs to calculate the startup timing.",
                    MessageType.None);
                return;
            }

            float splashDuration = splashConfig.Enabled
                ? splashConfig.MinimumDisplayDuration
                : 0f;
            float loadingDuration =
                loadingConfig.MinimumDisplayDuration;
            float total = splashDuration + loadingDuration;

            EditorGUILayout.HelpBox(
                $"Splash: {splashDuration:0.###}s · " +
                $"Loading: {loadingDuration:0.###}s · " +
                $"Minimum visible hold: {total:0.###}s · " +
                $"Transition: {transitionConfig.CoverDuration:0.###}s / " +
                $"{transitionConfig.RevealDuration:0.###}s",
                MessageType.None);
        }

        private void DrawActions()
        {
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorUiLayout.DrawSectionHeader("Actions");

            using (new EditorGUILayout.HorizontalScope())
            {
                if (EditorUiLayout.CompactButton(
                        "Find",
                        EditorUiMetrics.StandardActionWidth,
                        "Find missing startup configuration assets."))
                {
                    DiscoverMissingConfigs();
                    RecreateSerializedObjects();
                    SetPendingStatus();
                }

                if (EditorUiLayout.CompactButton(
                        "Validate",
                        EditorUiMetrics.StandardActionWidth,
                        "Validate the complete startup configuration."))
                {
                    ValidateStartup();
                }
            }
        }

        private void ValidateStartup()
        {
            if (!SettingsEditorUtility.CanEdit)
            {
                _status = "Validate startup while Unity is idle; validation inspects Bootstrap.";
                _statusType = MessageType.Info;
                return;
            }
            try
            {
                if (splashConfig == null)
                {
                    throw new InvalidOperationException(
                        "SplashConfig is not assigned.");
                }

                if (loadingConfig == null)
                {
                    throw new InvalidOperationException(
                        "LoadingConfig is not assigned.");
                }

                if (transitionConfig == null)
                {
                    throw new InvalidOperationException(
                        "TransitionConfig is not assigned.");
                }

                splashConfig.Validate();
                loadingConfig.Validate();
                transitionConfig.Validate();

                if (!transitionConfig.StartCovered)
                {
                    throw new InvalidOperationException(
                        "TransitionConfig must start covered to protect the " +
                        "first Unity frame.");
                }

                Color overlayColor = ReadTransitionOverlayColor();
                Color splashColor =
                    PlayerSettings.SplashScreen.backgroundColor;

                if (!ColorsApproximatelyEqual(
                        splashColor,
                        overlayColor))
                {
                    throw new InvalidOperationException(
                        "Unity Splash background and Bootstrap transition " +
                        "overlay colors do not match. Apply the seamless " +
                        "visual handoff color.");
                }

                _status =
                    "Startup configs and visual handoff are valid.";
                _statusType = MessageType.Info;
            }
            catch (Exception exception)
            {
                _status = exception.Message;
                _statusType = MessageType.Error;
            }
        }

        private void DiscoverMissingConfigs()
        {
            if (splashConfig == null)
            {
                splashConfig = SettingsEditorUtility.FindUniqueAsset<SplashConfig>("t:SplashConfig");
            }

            if (loadingConfig == null)
            {
                loadingConfig = SettingsEditorUtility.FindUniqueAsset<LoadingConfig>("t:LoadingConfig");
            }

            if (transitionConfig == null)
            {
                transitionConfig =
                    SettingsEditorUtility.FindUniqueAsset<TransitionConfig>("t:TransitionConfig");
            }
        }

        private void RecreateSerializedObjects()
        {
            _serializedSplash?.Dispose();
            _serializedLoading?.Dispose();
            _serializedTransition?.Dispose();
            _serializedSplash = splashConfig == null
                ? null
                : new SerializedObject(splashConfig);
            _serializedLoading = loadingConfig == null
                ? null
                : new SerializedObject(loadingConfig);
            _serializedTransition = transitionConfig == null
                ? null
                : new SerializedObject(transitionConfig);
        }

        private void ApplyVisualHandoff()
        {
            if (!SettingsEditorUtility.CanEdit)
            {
                return;
            }
            Scene scene = default;
            bool openedTemporarily = false;

            try
            {
                scene = OpenBootstrapScene(
                    out openedTemporarily);

                if (!openedTemporarily && scene.isDirty)
                {
                    throw new InvalidOperationException(
                        "Bootstrap scene has unsaved changes. Save or revert " +
                        "them before applying the startup background.");
                }

                Image overlay =
                    FindRequiredTransitionOverlay(scene);

                Undo.RecordObject(
                    overlay,
                    "Apply Seamless Startup Background");
                overlay.color = _startupBackgroundColor;
                EditorUtility.SetDirty(overlay);
                EditorSceneManager.MarkSceneDirty(scene);

                if (!EditorSceneManager.SaveScene(scene))
                {
                    throw new InvalidOperationException(
                        "Unity could not save the Bootstrap scene.");
                }

                PlayerSettings.SplashScreen.backgroundColor =
                    _startupBackgroundColor;
                AssetDatabase.SaveAssets();

                _status =
                    "Unity Splash and Bootstrap overlay now use the same " +
                    "startup background color.";
                _statusType = MessageType.Info;
            }
            catch (Exception exception)
            {
                _status = exception.Message;
                _statusType = MessageType.Error;
            }
            finally
            {
                if (openedTemporarily && scene.IsValid())
                {
                    EditorSceneManager.CloseScene(
                        scene,
                        true);
                }
            }
        }

        private Color ReadTransitionOverlayColor()
        {
            Scene scene = default;
            bool openedTemporarily = false;

            try
            {
                scene = OpenBootstrapScene(
                    out openedTemporarily);
                return FindRequiredTransitionOverlay(scene).color;
            }
            finally
            {
                if (openedTemporarily && scene.IsValid())
                {
                    EditorSceneManager.CloseScene(
                        scene,
                        true);
                }
            }
        }

        private Scene OpenBootstrapScene(
            out bool openedTemporarily)
        {
            string path = ResolveBootstrapScenePath();
            Scene scene = SceneManager.GetSceneByPath(path);
            if (scene.IsValid() && scene.isLoaded)
            {
                openedTemporarily = false;
                return scene;
            }

            openedTemporarily = true;
            return EditorSceneManager.OpenScene(
                path,
                OpenSceneMode.Additive);
        }

        private void SelectBootstrapScene(SceneAsset scene)
        {
            if (!SettingsEditorUtility.CanEdit || bootstrapScene == scene)
            {
                return;
            }

            Undo.RecordObject(this, "Select Startup Bootstrap Scene");
            bootstrapScene = scene;
            SetPendingStatus();
        }

        private string ResolveBootstrapScenePath()
        {
            if (bootstrapScene == null)
            {
                throw new InvalidOperationException(
                    "Bootstrap Scene is not assigned or its asset is missing. Select the intended scene.");
            }

            string path = AssetDatabase.GetAssetPath(bootstrapScene);
            if (string.IsNullOrEmpty(path) ||
                AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != bootstrapScene)
            {
                throw new InvalidOperationException("The selected Bootstrap Scene is not a saved scene asset.");
            }

            return path;
        }

        private void OnSelectionUndoRedo()
        {
            SetPendingStatus();
            Repaint();
        }

        private static Image FindRequiredTransitionOverlay(
            Scene scene)
        {
            UnityCanvasGroupFadeTransitionVisual transitionVisual = null;

            GameObject[] roots = scene.GetRootGameObjects();
            for (int rootIndex = 0;
                 rootIndex < roots.Length;
                 rootIndex++)
            {
                UnityCanvasGroupFadeTransitionVisual[] visuals =
                    roots[rootIndex]
                        .GetComponentsInChildren<
                            UnityCanvasGroupFadeTransitionVisual>(true);

                for (int visualIndex = 0;
                     visualIndex < visuals.Length;
                     visualIndex++)
                {
                    if (transitionVisual != null)
                    {
                        throw new InvalidOperationException(
                            "Bootstrap scene contains more than one " +
                            "UnityCanvasGroupFadeTransitionVisual.");
                    }

                    transitionVisual = visuals[visualIndex];
                }
            }

            if (transitionVisual == null)
            {
                throw new InvalidOperationException(
                    "Bootstrap scene does not contain a " +
                    "UnityCanvasGroupFadeTransitionVisual.");
            }

            Image[] overlays =
                transitionVisual.GetComponentsInChildren<Image>(true);

            if (overlays.Length != 1)
            {
                throw new InvalidOperationException(
                    "UnityCanvasGroupFadeTransitionVisual must contain " +
                    "exactly one Image used as its opaque overlay.");
            }

            return overlays[0];
        }

        private static bool ColorsApproximatelyEqual(
            Color left,
            Color right)
        {
            return Mathf.Approximately(left.r, right.r) &&
                   Mathf.Approximately(left.g, right.g) &&
                   Mathf.Approximately(left.b, right.b) &&
                   Mathf.Approximately(left.a, right.a);
        }

        private void ApplyChanges(
            SerializedObject serialized,
            UnityEngine.Object target,
            string undoName)
        {
            if (!SettingsEditorUtility.CanEdit)
            {
                serialized.Update();
                return;
            }
            Undo.RecordObject(target, undoName);
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(target);
            SetPendingStatus();
        }

        private void SetPendingStatus()
        {
            _status = "Startup selection or configuration changed. Validate startup.";
            _statusType = MessageType.Info;
        }

    }
}
