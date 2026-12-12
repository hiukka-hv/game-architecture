using System;
using Game.Persistent;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Save.Editor;

namespace Game.Editor
{
    public sealed class PlayerProgressManagerWindow : EditorWindow
    {
        [SerializeField] private PlayerCloudConfig config;
        [SerializeField] private PlayerProgressCloudConfig cloud;
        private PlayerProgressEditorUtility _cache;
        private SerializedObject _serializedConfig;
        private UnityEditor.Editor _cloudEditor;
        private Vector2 _scroll;
        private string _creationError;
        [MenuItem("Tools/Unity Architect/Player Progress/Player Progress Manager")]
        public static void Open()
        {
            GetWindow<PlayerProgressManagerWindow>().Show();
        }

        internal static void Open(PlayerProgressCloudConfig selectedCloud)
        {
            PlayerProgressManagerWindow window = GetWindow<PlayerProgressManagerWindow>();
            window.config = null;
            window.cloud = selectedCloud;
            window.RebuildSelection();
            window.Show();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Player Progress");
            minSize = new Vector2(240f, 300f);
            _cache = new PlayerProgressEditorUtility();
            _cache.Changed += OnCacheChanged;
            RebuildSelection();
        }

        private void OnDisable()
        {
            _cache?.Dispose();
            _cache = null;
            _serializedConfig?.Dispose();
            _serializedConfig = null;
            DestroyCloudEditor();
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
            if (_cache == null)
            {
                return;
            }
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorUiLayout.DrawPageHeader("Player Progress", "Configure cloud storage and platform login choices.");
            if (EditorUiLayout.CompactButton("Refresh"))
            {
                _cache.Invalidate();
            }
            if (!PlayerProgressEditorUtility.CanEdit)
            {
                EditorUiPage.Hint("Configuration is read-only during Play Mode, compilation and import.");
            }
            using (new EditorGUI.DisabledScope(!PlayerProgressEditorUtility.CanEdit))
            {
                DrawConfiguration();
                EditorUiPage.Hint(_cache.Summary);
                EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
                DrawCloudBackend();
            }
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            DrawValidationAndSetup();
            EditorGUILayout.EndScrollView();
            EditorUiLayout.DrawStatus(PlayerProgressEditorUtility.CanEdit ? "Ready" : "Read-only");
        }

        private void DrawCloudBackend()
        {
            using (EditorUiPage.Card("Cloud backend"))
            {
                PlayerProgressCloudConfig next = (PlayerProgressCloudConfig)EditorGUILayout.ObjectField(
                    cloud, typeof(PlayerProgressCloudConfig), false);
                if (next != cloud)
                {
                    AssignCloud(next);
                }
                if (EditorUiLayout.CompactButton("Create cloud…"))
                {
                    ShowCreateCloudMenu();
                }
                if (cloud != null)
                {
                    if (EditorUiLayout.CompactButton("Open cloud Inspector"))
                    {
                        Selection.activeObject = cloud;
                    }
                    _cloudEditor?.OnInspectorGUI();
                }
            }
        }

        private void ShowCreateCloudMenu()
        {
            GenericMenu menu = new GenericMenu();
            foreach (Type type in _cache.CloudTypes)
            {
                Type selectedType = type;
                menu.AddItem(new GUIContent(type.FullName), false, () => CreateCloud(selectedType));
            }
            if (_cache.CloudTypes.Length == 0)
            {
                menu.AddDisabledItem(new GUIContent("No cloud implementations available"));
            }
            menu.ShowAsContext();
        }

        private void DrawValidationAndSetup()
        {
            using (EditorUiPage.Card("Validation and runtime setup"))
            {
                if (!string.IsNullOrEmpty(_cache.ValidationError))
                {
                    EditorGUILayout.HelpBox(_cache.ValidationError, MessageType.Error);
                }
                if (!string.IsNullOrEmpty(_creationError))
                {
                    EditorGUILayout.HelpBox(_creationError, MessageType.Error);
                }
                EditorUiPage.Hint("Assign the application config in the Player Account installer. " +
                    "Login, save and restore are performed in the game. Cloud restore asks the player " +
                    "and reloads through Init. Local checkpoints and cloud auto-save are separate.");
                if (EditorUiLayout.CompactButton("Open Save Manager"))
                {
                    SaveManagerWindow.Open();
                }
            }
        }

        private void DrawConfiguration()
        {
            using (EditorUiPage.Card("Application config"))
            {
                PlayerCloudConfig next = (PlayerCloudConfig)EditorGUILayout.ObjectField(
                    config, typeof(PlayerCloudConfig), false);
                if (next != config)
                {
                    SelectConfig(next);
                }
                if (config == null)
                {
                    EditorUiPage.Hint("Choose an application config explicitly. Editing a cloud alone " +
                        "does not assign it to the application.");
                    if (_cache.Configs.Length > 0 && EditorUiLayout.CompactButton("Choose existing config…"))
                    {
                        GenericMenu menu = new GenericMenu();
                        foreach (PlayerCloudConfig candidate in _cache.Configs)
                        {
                            PlayerCloudConfig selected = candidate;
                            menu.AddItem(new GUIContent(AssetDatabase.GetAssetPath(candidate)), false, () =>
                            {
                                SelectConfig(selected);
                                Repaint();
                            });
                        }
                        menu.ShowAsContext();
                    }
                }
                else if (EditorUiLayout.CompactButton("Open config Inspector"))
                {
                    Selection.activeObject = config;
                }
                if (EditorUiLayout.CompactButton("Create app config…"))
                {
                    ScriptableObject created = CreateConfig(typeof(PlayerCloudConfig));
                    if (created != null)
                    {
                        config = (PlayerCloudConfig)created;
                        cloud = config.SelectedCloud;
                        RebuildSelection();
                    }
                }
            }
        }

        internal PlayerCloudConfig SelectedConfig => config;
        internal PlayerProgressCloudConfig SelectedCloud => cloud;

        internal void SelectConfig(PlayerCloudConfig selected)
        {
            config = selected;
            cloud = config == null ? null : config.SelectedCloud;
            RebuildSelection();
        }

        internal void AssignCloud(PlayerProgressCloudConfig next)
        {
            if (!PlayerProgressEditorUtility.CanEdit)
            {
                return;
            }
            if (_serializedConfig != null)
            {
                _serializedConfig.Update();
                _serializedConfig.FindProperty("selectedCloud").objectReferenceValue = next;
                _serializedConfig.ApplyModifiedProperties();
            }
            cloud = next;
            RebuildSelection();
        }

        private void CreateCloud(Type type)
        {
            ScriptableObject created = CreateConfig(type);
            if (created != null)
            {
                AssignCloud((PlayerProgressCloudConfig)created);
            }
        }

        private ScriptableObject CreateConfig(Type type)
        {
            if (!PlayerProgressEditorUtility.CanEdit)
            {
                return null;
            }
            string path = EditorUtility.SaveFilePanelInProject("Create player cloud config",
                type.Name, "asset", "Choose a new asset path. Existing files will not be overwritten.");
            if (string.IsNullOrEmpty(path))
            {
                return null;
            }
            try
            {
                ScriptableObject asset = PlayerProgressEditorUtility.CreateAsset(type, path);
                _creationError = null;
                _cache.Invalidate();
                return asset;
            }
            catch (Exception error)
            {
                _creationError = error.Message;
                return null;
            }
        }

        private void RebuildSelection()
        {
            _serializedConfig?.Dispose();
            _serializedConfig = config == null ? null : new SerializedObject(config);
            DestroyCloudEditor();
            if (cloud != null)
            {
                _cloudEditor = UnityEditor.Editor.CreateEditor(cloud);
                if (_cloudEditor is PlayerProgressCloudConfigEditor cloudEditor)
                {
                    cloudEditor.ShowManagerButton = false;
                }
            }
            _cache?.SelectCloud(cloud);
        }

        private void OnCacheChanged()
        {
            if (config != null && config.SelectedCloud != cloud)
            {
                cloud = config.SelectedCloud;
                RebuildSelection();
            }
            Repaint();
        }

        private void DestroyCloudEditor()
        {
            if (_cloudEditor != null)
            {
                DestroyImmediate(_cloudEditor);
                _cloudEditor = null;
            }
        }
    }
}
