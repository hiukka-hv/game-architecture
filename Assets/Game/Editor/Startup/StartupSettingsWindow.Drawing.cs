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
    public sealed partial class StartupSettingsWindow
    {
        private void DrawConfigSelectors()
        {
            using (EditorUiPage.Card("Configuration"))
            {
                EditorUiPage.Hint(
                    "Find selects only unique configs. If multiple configs exist, " +
                    "choose the assets used by this application explicitly.");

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
        }

        private void DrawSplashSettings()
        {
            using (EditorUiPage.Card("Splash"))
            {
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
        }

        private void DrawLoadingSettings()
        {
            using (EditorUiPage.Card("Loading"))
            {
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
        }

        private void DrawTransitionSettings()
        {
            using (EditorUiPage.Card("Transition"))
            {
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
        }

        private void DrawVisualHandoffSettings()
        {
            using (EditorUiPage.Card("Seamless Visual Handoff"))
            {
                EditorUiPage.Hint(
                    "Use one opaque background color for the Unity Splash and " +
                    "the persistent transition overlay. This prevents a color " +
                    "flash before Splash or Loading owns the screen.");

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
        }

        private void DrawCombinedSummary()
        {
            using (EditorUiPage.Card("Combined Timing"))
            {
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
        }

        private void DrawActions()
        {
            using (EditorUiPage.Card("Actions"))
            {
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
        }
    }
}
