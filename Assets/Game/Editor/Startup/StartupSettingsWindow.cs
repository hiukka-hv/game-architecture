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
    public sealed partial class StartupSettingsWindow : EditorWindow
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
            using (EditorUiPage.Page())
            {
                DrawWindow();
            }
        }

        private void DrawWindow()
        {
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
                ValidateConfigs();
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

        private void ValidateConfigs()
        {
            if (splashConfig == null)
            {
                throw new InvalidOperationException("SplashConfig is not assigned.");
            }

            if (loadingConfig == null)
            {
                throw new InvalidOperationException("LoadingConfig is not assigned.");
            }

            if (transitionConfig == null)
            {
                throw new InvalidOperationException("TransitionConfig is not assigned.");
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

        private void OnSelectionUndoRedo()
        {
            SetPendingStatus();
            Repaint();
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
