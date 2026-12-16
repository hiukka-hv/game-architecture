using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Audio.Editor;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Scene.Editor;
using UnityArchitect.Platforms.Unity.Save.Editor;

namespace Game.Editor
{
    public sealed partial class ArchitectureDashboardWindow
    {
        private const float QuickActionWidth = 104f;
        private const float HealthButtonWidth = 148f;

        private void DrawOverview()
        {
            DrawSection("Runtime Dependency Direction");
            EditorGUILayout.SelectableLabel(
                "Core  →  Systems  →  Platforms.Unity  →  GameFlow  →  Game",
                EditorStyles.textField,
                GUILayout.Height(EditorUiMetrics.ControlHeight));

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            DrawProjectMetrics();

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            DrawArchitectureHealth();

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            DrawQuickActions();
        }

        private void DrawProjectMetrics()
        {
            DrawSection("Project");
            DrawMetric("Unity", Application.unityVersion);
            DrawMetric("Platform", EditorUserBuildSettings.activeBuildTarget.ToString());
            DrawMetric("Scenes in Build", EditorBuildSettings.scenes.Length.ToString());
            DrawMetric("Runtime Assemblies", CountAssemblies(false).ToString());
            DrawMetric("Editor Assemblies", CountAssemblies(true).ToString());
            DrawMetric("Modules", ArchitectureProjectAnalyzer.CollectModules().Length.ToString());
        }

        private void DrawArchitectureHealth()
        {
            DrawSection("Architecture Health");

            if (_results.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    "Architecture health has not been checked in this window session.",
                    MessageType.None);
            }
            else
            {
                int failures = 0;

                for (int index = 1; index < _results.Count; index++)
                {
                    if (!_results[index].Success)
                    {
                        failures++;
                    }
                }

                EditorGUILayout.HelpBox(
                    failures == 0
                        ? $"Healthy: {_results.Count - 1} checks passed."
                        : $"Architecture issues: {failures}. Open Validation for details.",
                    failures == 0 ? MessageType.Info : MessageType.Warning);
            }

            if (EditorUiLayout.CompactButton(
                    "Run Health Check",
                    HealthButtonWidth,
                    "Run the existing architecture validation checks."))
            {
                ValidateProject();
                _tab = 2;
            }

            ArchitectureStartupTimingReport startup = ArchitectureStartupTimingMonitor.GetReport();

            if (startup.samples.Count == 0)
            {
                return;
            }

            DrawMetric("Last Play timing samples", startup.samples.Count.ToString());

            if (EditorUiLayout.CompactButton(
                    "View Startup Timing",
                    HealthButtonWidth,
                    "Inspect timings captured from existing scene logs."))
            {
                _tab = 4;
            }
        }

        private void DrawQuickActions()
        {
            DrawSection("Quick Actions");

            DrawActionRow(
                "Packages",
                "Open Unity Architect Package Setup.",
                () => EditorApplication.ExecuteMenuItem("Tools/Unity Architect/Package Setup"),
                "Pipeline",
                "Select the first GameFlow Pipeline asset.",
                () => SelectFirstAsset("t:GameFlowPipelineConfig"));
            DrawActionRow(
                "Scene Asset",
                "Select the first Scene Catalog asset.",
                () => SelectFirstAsset("t:SceneCatalog"),
                "Scene Manager",
                "Open Scene Catalog Manager.",
                SceneCatalogWindow.Open);
            DrawActionRow(
                "Debug Config",
                "Select the first Diagnostics UI configuration.",
                () => SelectFirstAsset("t:DiagnosticsUiConfig"),
                "Log Config",
                "Select the first Log configuration.",
                () => SelectFirstAsset("t:LogConfig"));
            DrawActionRow(
                "Save",
                "Open Save Manager.",
                SaveManagerWindow.Open,
                "Settings",
                "Open Settings Manager.",
                SettingsManagerWindow.Open);
            DrawActionRow(
                "Audio",
                "Open Audio Manager.",
                AudioManagerWindow.Open,
                "Addressables",
                "Open Addressables Groups.",
                () => EditorApplication.ExecuteMenuItem("Window/Asset Management/Addressables/Groups"));
            DrawActionRow(
                "Localization",
                "Select the first Localization configuration.",
                () => SelectFirstAsset("t:LocalizationConfig"),
                "Persistent",
                "Select the Persistent services scene.",
                () => Selection.activeObject = AssetDatabase.LoadMainAssetAtPath(
                    GameShellPaths.PersistentScene));
            DrawActionRow(
                "Game Setup",
                "Copy template, example and shell assets into the game's folder.",
                GameSetupWindow.Open,
                "Startup",
                "Open Startup Settings.",
                () => EditorApplication.ExecuteMenuItem("Tools/Unity Architect/Startup/Startup Settings"));
        }

        private static void DrawActionRow(
            string leftLabel,
            string leftTooltip,
            Action leftAction,
            string rightLabel,
            string rightTooltip,
            Action rightAction)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (EditorUiLayout.CompactButton(leftLabel, QuickActionWidth, leftTooltip))
                {
                    leftAction();
                }

                if (EditorUiLayout.CompactButton(rightLabel, QuickActionWidth, rightTooltip))
                {
                    rightAction();
                }
            }
        }

        private void DrawModules()
        {
            DrawSection("Discovered Modules");
            EditorGUILayout.HelpBox(
                "Modules are discovered from compiled assemblies. Systems modules must stay engine-independent; " +
                "Unity adapters belong to Platforms.Unity.",
                MessageType.None);

            DrawSearchField(ref _moduleSearch, "Filter by type, namespace, layer or assembly");

            ArchitectureModuleInfo[] modules =
                ArchitectureProjectAnalyzer.CollectModules();

            for (int index = 0; index < modules.Length; index++)
            {
                ArchitectureModuleInfo module = modules[index];
                if (!MatchesSearch(
                        _moduleSearch,
                        module.DisplayName,
                        module.TypeName,
                        module.Layer,
                        module.Assembly))
                {
                    continue;
                }

                using (EditorUiPage.Card())
                {
                    EditorGUILayout.LabelField(
                        module.DisplayName,
                        EditorStyles.boldLabel);
                    DrawMetric("Layer", module.Layer);
                    DrawMetric("Assembly", module.Assembly);
                    DrawMetric(
                        "Dependencies",
                        module.DependencyStatus);
                    EditorGUILayout.SelectableLabel(
                        module.TypeName,
                        EditorStyles.miniLabel,
                        GUILayout.Height(18f));
                }
            }
        }

        private void DrawAssemblies()
        {
            DrawSection("Assembly Boundaries");
            DrawSearchField(ref _assemblySearch, "Filter assembly or reference");

            ArchitectureAssemblyInfo[] assemblies =
                ArchitectureProjectAnalyzer.CollectAssemblies();

            for (int index = 0; index < assemblies.Length; index++)
            {
                ArchitectureAssemblyInfo assembly = assemblies[index];

                bool matches = MatchesSearch(
                    _assemblySearch,
                    assembly.Name);
                for (int referenceIndex = 0;
                     !matches &&
                     referenceIndex < assembly.References.Count;
                     referenceIndex++)
                {
                    matches = MatchesSearch(
                        _assemblySearch,
                        assembly.References[referenceIndex]);
                }

                if (!matches)
                {
                    continue;
                }

                using (EditorUiPage.Card())
                {
                    EditorGUILayout.LabelField(
                        assembly.Name,
                        EditorStyles.boldLabel);
                    DrawMetric(
                        "Sources",
                        assembly.SourceCount.ToString());
                    DrawMetric(
                        "References",
                        assembly.References.Count.ToString());

                    for (int referenceIndex = 0;
                         referenceIndex < assembly.References.Count;
                         referenceIndex++)
                    {
                        EditorGUILayout.LabelField(
                            "  → " + assembly.References[referenceIndex],
                            EditorStyles.miniLabel);
                    }
                }
            }
        }

        private static int CountAssemblies(bool editorOnly)
        {
            ArchitectureAssemblyInfo[] assemblies =
                ArchitectureProjectAnalyzer.CollectAssemblies();
            int count = 0;

            for (int index = 0; index < assemblies.Length; index++)
            {
                if (assemblies[index].EditorOnly == editorOnly)
                {
                    count++;
                }
            }

            return count;
        }

        private static void SelectFirstAsset(string filter)
        {
            string[] guids = AssetDatabase.FindAssets(filter);
            if (guids.Length == 0) return;

            Selection.activeObject =
                AssetDatabase.LoadMainAssetAtPath(
                    AssetDatabase.GUIDToAssetPath(guids[0]));
        }

        private static void DrawSection(string title)
        {
            EditorUiLayout.DrawSectionHeader(title);
        }

        private static void DrawMetric(string label, string value)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(label, GUILayout.Width(180f));
                EditorGUILayout.SelectableLabel(
                    value,
                    GUILayout.Height(EditorUiMetrics.ControlHeight));
            }
        }
    }
}
