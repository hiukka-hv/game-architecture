using System;
using Game.Loading;
using Game.Splash;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    public sealed class StartupSettingsWindow : EditorWindow
    {
        private SplashConfig _splashConfig;
        private LoadingConfig _loadingConfig;
        private SerializedObject _serializedSplash;
        private SerializedObject _serializedLoading;
        private string _status = "Assign both configs, then validate.";
        private MessageType _statusType = MessageType.Info;

        [MenuItem("Tools/Unity Architect/Startup/Startup Settings")]
        public static void Open()
        {
            StartupSettingsWindow window =
                GetWindow<StartupSettingsWindow>();
            window.titleContent = new GUIContent("Startup Settings");
            window.minSize = new Vector2(520f, 360f);
            window.Show();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Startup Settings");
            minSize = new Vector2(520f, 360f);
            DiscoverMissingConfigs();
            RecreateSerializedObjects();
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField(
                "Startup Presentation",
                EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Edit the splash and loading hold durations together. " +
                "Runtime startup order remains owned by GameFlow.",
                MessageType.Info);

            DrawConfigSelectors();

            bool playing =
                EditorApplication.isPlayingOrWillChangePlaymode;
            if (playing)
            {
                EditorGUILayout.HelpBox(
                    "Asset editing is disabled while entering or running " +
                    "Play Mode.",
                    MessageType.Warning);
            }

            using (new EditorGUI.DisabledScope(playing))
            {
                DrawSplashSettings();
                DrawLoadingSettings();
            }

            DrawCombinedSummary();
            DrawActions();
            EditorGUILayout.HelpBox(_status, _statusType);
        }

        private void DrawConfigSelectors()
        {
            SplashConfig nextSplash =
                (SplashConfig)EditorGUILayout.ObjectField(
                    "Splash Config",
                    _splashConfig,
                    typeof(SplashConfig),
                    false);
            LoadingConfig nextLoading =
                (LoadingConfig)EditorGUILayout.ObjectField(
                    "Loading Config",
                    _loadingConfig,
                    typeof(LoadingConfig),
                    false);

            if (nextSplash != _splashConfig ||
                nextLoading != _loadingConfig)
            {
                _splashConfig = nextSplash;
                _loadingConfig = nextLoading;
                RecreateSerializedObjects();
                SetPendingStatus();
            }
        }

        private void DrawSplashSettings()
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Splash", EditorStyles.boldLabel);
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
                new GUIContent("Minimum Duration"));
            if (EditorGUI.EndChangeCheck())
            {
                ApplyChanges(
                    _serializedSplash,
                    _splashConfig,
                    "Edit Splash Startup Settings");
            }
        }

        private void DrawLoadingSettings()
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Loading", EditorStyles.boldLabel);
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
                new GUIContent("Minimum Duration"));
            if (EditorGUI.EndChangeCheck())
            {
                ApplyChanges(
                    _serializedLoading,
                    _loadingConfig,
                    "Edit Loading Startup Settings");
            }
        }

        private void DrawCombinedSummary()
        {
            EditorGUILayout.Space(10f);
            EditorGUILayout.LabelField(
                "Combined Timing",
                EditorStyles.boldLabel);

            if (_splashConfig == null || _loadingConfig == null)
            {
                EditorGUILayout.HelpBox(
                    "Assign both configs to calculate the startup hold.",
                    MessageType.None);
                return;
            }

            float splashDuration = _splashConfig.Enabled
                ? _splashConfig.MinimumDisplayDuration
                : 0f;
            float loadingDuration =
                _loadingConfig.MinimumDisplayDuration;
            float total = splashDuration + loadingDuration;

            EditorGUILayout.HelpBox(
                $"Splash: {splashDuration:0.###}s · " +
                $"Loading: {loadingDuration:0.###}s · " +
                $"Total minimum hold: {total:0.###}s",
                MessageType.None);
        }

        private void DrawActions()
        {
            EditorGUILayout.Space(8f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Find Configs", GUILayout.Height(30f)))
                {
                    DiscoverMissingConfigs();
                    RecreateSerializedObjects();
                    SetPendingStatus();
                }

                if (GUILayout.Button("Validate Both", GUILayout.Height(30f)))
                {
                    ValidateBoth();
                }
            }
        }

        private void ValidateBoth()
        {
            try
            {
                if (_splashConfig == null)
                {
                    throw new InvalidOperationException(
                        "SplashConfig is not assigned.");
                }

                if (_loadingConfig == null)
                {
                    throw new InvalidOperationException(
                        "LoadingConfig is not assigned.");
                }

                _splashConfig.Validate();
                _loadingConfig.Validate();
                _status =
                    "SplashConfig and LoadingConfig are valid.";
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
            if (_splashConfig == null)
            {
                _splashConfig = FindFirstAsset<SplashConfig>();
            }

            if (_loadingConfig == null)
            {
                _loadingConfig = FindFirstAsset<LoadingConfig>();
            }
        }

        private void RecreateSerializedObjects()
        {
            _serializedSplash = _splashConfig == null
                ? null
                : new SerializedObject(_splashConfig);
            _serializedLoading = _loadingConfig == null
                ? null
                : new SerializedObject(_loadingConfig);
        }

        private void ApplyChanges(
            SerializedObject serialized,
            UnityEngine.Object target,
            string undoName)
        {
            Undo.RecordObject(target, undoName);
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(target);
            SetPendingStatus();
        }

        private void SetPendingStatus()
        {
            _status = "Configuration changed. Validate both assets.";
            _statusType = MessageType.Info;
        }

        private static TAsset FindFirstAsset<TAsset>()
            where TAsset : UnityEngine.Object
        {
            string[] guids =
                AssetDatabase.FindAssets($"t:{typeof(TAsset).Name}");
            if (guids.Length == 0)
            {
                return null;
            }

            Array.Sort(guids, StringComparer.Ordinal);
            string path = AssetDatabase.GUIDToAssetPath(guids[0]);
            return AssetDatabase.LoadAssetAtPath<TAsset>(path);
        }
    }
}
