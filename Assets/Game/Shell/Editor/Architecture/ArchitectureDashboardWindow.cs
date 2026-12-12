using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Audio.Editor;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Scene.Editor;
using UnityArchitect.Platforms.Unity.Save.Editor;

namespace Game.Editor
{
    public sealed partial class ArchitectureDashboardWindow : EditorWindow
    {
        private readonly List<ArchitectureValidationResult> _results =
            new List<ArchitectureValidationResult>();

        private Vector2 _scroll;
        private int _tab;
        private string _moduleSearch = string.Empty;
        private string _assemblySearch = string.Empty;
        private bool _onlyValidationIssues;

        [MenuItem("Tools/Unity Architect/Architecture Dashboard")]
        public static void Open()
        {
            ArchitectureDashboardWindow window =
                GetWindow<ArchitectureDashboardWindow>();

            window.titleContent = new GUIContent("Architecture");
            window.minSize = EditorUiMetrics.DefaultManagerMinSize;
            window.Show();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Architecture");
            minSize = EditorUiMetrics.DefaultManagerMinSize;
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
                "Unity Architect Dashboard",
                "Inspect assembly boundaries, validate project composition, " +
                "and open architecture assets from one place.");

            _tab = EditorUiPage.Tabs(_tab, new[] { "Overview", "Modules", "Validation", "Assemblies", "Startup Timing" });

            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            switch (_tab)
            {
                case 0:
                    DrawOverview();
                    break;
                case 1:
                    DrawModules();
                    break;
                case 2:
                    DrawValidation();
                    break;
                case 3:
                    DrawAssemblies();
                    break;
                case 4:
                    DrawStartupTiming();
                    break;
            }

            EditorGUILayout.EndScrollView();
        }
    }
}
