using System;
using System.Text;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Save;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Platforms.Unity.Save.Editor
{
    public sealed partial class SaveManagerWindow : EditorWindow
    {
        private const float WideLayoutThreshold = 620f;
        private static readonly UTF8Encoding StrictUtf8 =
            new UTF8Encoding(false, true);
        private static readonly GUILayoutOption[] SearchFieldOptions =
        {
            GUILayout.Height(EditorUiMetrics.ToolbarHeight)
        };
        private static readonly GUILayoutOption[] FixedEntryListOptions =
        {
            GUILayout.Width(270f),
            GUILayout.ExpandHeight(true)
        };
        private static readonly GUILayoutOption[] FlexibleEntryListOptions =
        {
            GUILayout.MinHeight(180f),
            GUILayout.ExpandWidth(true)
        };
        private static readonly GUILayoutOption[] ControlHeightOptions =
        {
            GUILayout.Height(EditorUiMetrics.ControlHeight)
        };
        private static readonly GUILayoutOption[] PayloadOptions =
        {
            GUILayout.ExpandHeight(true)
        };
        private static readonly GUILayoutOption[] MetricLabelOptions =
        {
            GUILayout.Width(110f)
        };
        private static readonly GUILayoutOption[] MetricValueOptions =
        {
            GUILayout.Height(18f)
        };

        private readonly List<SaveFileEntry> _entries =
            new List<SaveFileEntry>();
        private readonly EditorUiList.SearchFilter<SaveFileEntry>
            _entryFilter =
                new EditorUiList.SearchFilter<SaveFileEntry>(MatchesEntrySearch);
        private readonly GUIContent _slotCountContent =
            new GUIContent("Slots (0)");
        private int _entryVersion;
        private int _saveFileCount;

        [SerializeField]
        private SaveConfig _config;
        private Vector2 _listScroll;
        private Vector2 _previewScroll;
        private string _search = string.Empty;
        private string _selectedPath;
        private string _resolvedDirectory = string.Empty;
        private string _status = "Ready";

        [MenuItem("Tools/Unity Architect/Save/Save Manager")]
        public static void Open()
        {
            SaveManagerWindow window =
                GetWindow<SaveManagerWindow>();
            window.titleContent = new GUIContent("Save Manager");
            window.minSize = EditorUiMetrics.DefaultManagerMinSize;
            window.Show();
        }

        public static void Open(SaveConfig config)
        {
            SaveManagerWindow window =
                GetWindow<SaveManagerWindow>();
            window.titleContent = new GUIContent("Save Manager");
            window.minSize = EditorUiMetrics.DefaultManagerMinSize;
            SaveEditorDataUtility.SetActiveConfig(config);
            window._config = config;
            window._selectedPath = null;
            window.RefreshEntries();
            window.Show();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Save Manager");
            minSize = EditorUiMetrics.DefaultManagerMinSize;
            SaveEditorDataUtility.ActiveSelectionChanged += RefreshActiveConfig;
            EditorApplication.projectChanged += RefreshActiveConfig;
            RefreshActiveConfig();
        }

        private void OnDisable()
        {
            SaveEditorDataUtility.ActiveSelectionChanged -= RefreshActiveConfig;
            EditorApplication.projectChanged -= RefreshActiveConfig;
        }

        private void RefreshActiveConfig()
        {
            _config = SaveEditorDataUtility.FindDefaultConfig();
            _selectedPath = null;
            RefreshEntries();
            Repaint();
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
                "Local Save Manager",
                "Inspect and manage Editor saves under persistentDataPath.");

            SaveConfig nextConfig =
                (SaveConfig)EditorGUILayout.ObjectField("Save Config", _config, typeof(SaveConfig), false);
            if (nextConfig != _config)
            {
                SaveEditorDataUtility.SetActiveConfig(nextConfig);
                _config = nextConfig;
                _selectedPath = null;
                RefreshEntries();
            }

            if (_config == null)
            {
                EditorGUILayout.HelpBox(
                    "Choose a SaveConfig explicitly when multiple configs exist, or create one.",
                    MessageType.Warning);

                bool editorBusy =
                    EditorUiProperty.IsAuthoringBusy();

                using (new EditorGUI.DisabledScope(editorBusy))
                {
                    if (EditorUiLayout.PrimaryButton("Create Save Config..."))
                    {
                        try
                        {
                            CreateSaveConfig();
                        }
                        catch (Exception exception)
                        {
                            Debug.LogException(exception);
                            EditorUtility.DisplayDialog("Create Save Config", exception.Message, "OK");
                        }
                    }
                }

                return;
            }

            DrawDirectoryToolbar();

            if (EditorGUIUtility.currentViewWidth < WideLayoutThreshold)
            {
                DrawEntryList(false);
                EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
                DrawSelectedEntry();
            }
            else
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    DrawEntryList(true);
                    DrawSelectedEntry();
                }
            }

            EditorUiLayout.DrawStatus(_status);
        }
    }
}
