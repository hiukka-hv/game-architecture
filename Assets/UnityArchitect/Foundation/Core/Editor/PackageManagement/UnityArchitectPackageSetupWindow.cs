using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;

namespace UnityArchitect.Editor.PackageManagement
{
    /// <summary>
    /// Editor window that lists module package requirements and lets the user import archives, install, and check updates.
    /// </summary>
    public sealed partial class UnityArchitectPackageSetupWindow : EditorWindow
    {
        private const float OuterPadding = 8f;
        private const float SectionSpacing = 6f;
        private const float ControlHeight = 20f;
        private const float PrimaryActionHeight = 26f;
        private const float ButtonHorizontalPadding = 14f;
        private const float MinimumWindowWidth = 620f;
        private const float MinimumWindowHeight = 420f;
        private const float NameColumnWidth = 180f;
        private const float VersionColumnWidth = 150f;
        private const float RegistryUrlColumnWidth = 220f;
        private const float ToolbarButtonWidth = 88f;
        private const float ModuleSpacing = 4f;
        private const string ReadyButtonLabel = "Requirements Ready";
        private const string InstallButtonLabel = "Install / Update to Recommended";

        private Vector2 _scroll;
        [SerializeField]
        private string _focusedModuleId = string.Empty;
        private bool _catalogRefreshScheduled;
        private bool _snapshotRefreshScheduled;
        private UnityArchitectPackageSetupSnapshot _snapshot;

        private bool IsSnapshotCurrent => _snapshot != null && _snapshot.HasInstalledSnapshot &&
            !_catalogRefreshScheduled && !_snapshotRefreshScheduled && UnityArchitectPackageInstaller.HasInstalledPackageSnapshot;

        private bool CanUseSnapshot => IsSnapshotCurrent
            && !UnityArchitectPackageInstaller.IsBusy
            && UnityArchitectPackageInstaller.IsEditorAvailable;

        [MenuItem("Tools/Unity Architect/Package Setup")]
        public static void Open()
        {
            Open(string.Empty);
        }

        public static void Open(string moduleId)
        {
            UnityArchitectPackageSetupWindow window = GetWindow<UnityArchitectPackageSetupWindow>();
            window.titleContent = new GUIContent("Package Setup");
            window.minSize = new Vector2(MinimumWindowWidth, MinimumWindowHeight);
            window._focusedModuleId = moduleId ?? string.Empty;
            window._scroll = Vector2.zero;
            window.Show();
            window.Focus();
            window.Repaint();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Package Setup");
            minSize = new Vector2(MinimumWindowWidth, MinimumWindowHeight);
            UnityArchitectPackageInstaller.Changed += ScheduleSnapshotRefresh;
            EditorApplication.projectChanged += HandleProjectChanged;
            Events.registeredPackages += HandleRegisteredPackages;
            RefreshAll();
        }

        private void OnDisable()
        {
            UnityArchitectPackageInstaller.Changed -= ScheduleSnapshotRefresh;
            EditorApplication.projectChanged -= HandleProjectChanged;
            Events.registeredPackages -= HandleRegisteredPackages;
            EditorApplication.delayCall -= RefreshCatalogAfterProjectChanged;
            _catalogRefreshScheduled = false;
            EditorApplication.delayCall -= RefreshSnapshot;
            _snapshotRefreshScheduled = false;
        }

        private void ScheduleSnapshotRefresh()
        {
            if (_snapshotRefreshScheduled)
            {
                return;
            }

            _snapshotRefreshScheduled = true;
            EditorApplication.delayCall += RefreshSnapshot;
            Repaint();
        }

        private void RefreshSnapshot()
        {
            EditorApplication.delayCall -= RefreshSnapshot;
            _snapshotRefreshScheduled = false;
            if (this == null)
            {
                return;
            }

            _snapshot = UnityArchitectPackageSetupSnapshot.Capture();
            Repaint();
        }

        private void HandleProjectChanged()
        {
            if (_catalogRefreshScheduled)
            {
                return;
            }

            _catalogRefreshScheduled = true;
            EditorApplication.delayCall += RefreshCatalogAfterProjectChanged;
        }

        private void RefreshCatalogAfterProjectChanged()
        {
            EditorApplication.delayCall -= RefreshCatalogAfterProjectChanged;
            _catalogRefreshScheduled = false;

            if (this == null)
            {
                return;
            }

            UnityArchitectPackageCatalog.Refresh();
            ScheduleSnapshotRefresh();
        }

        private void HandleRegisteredPackages(PackageRegistrationEventArgs packageChanges)
        {
            RefreshAll();
        }

        private void RefreshAll()
        {
            UnityArchitectPackageCatalog.Refresh();
            UnityArchitectPackageInstaller.Refresh();
            ScheduleSnapshotRefresh();
        }

        private void OnGUI()
        {
            using (new EditorGUILayout.VerticalScope(PageStyle))
            {
                DrawWindow();
            }
        }

        private void DrawWindow()
        {
            DrawPageHeader(
                "Unity Architect Package Setup",
                "Install only the external packages required by the " +
                "modules this project uses. Each module owns its package " +
                "requirements; this window discovers, validates, and " +
                "deduplicates them.");

            EditorGUILayout.HelpBox(
                UnityArchitectPackageInstaller.Status,
                UnityArchitectPackageInstaller.IsBusy
                    ? MessageType.Info
                    : MessageType.None);

            DrawToolbar();

            if (_snapshot == null)
            {
                EditorGUILayout.HelpBox("Checking package requirements…", MessageType.Info);
                return;
            }

            EditorGUILayout.Space(SectionSpacing);
            DrawCatalogIssues(_snapshot.Issues);

            IReadOnlyList<UnityArchitectPackageSetupSnapshot.ModuleState> modules = _snapshot.Modules;
            float moduleActionWidth = 0f;
            moduleActionWidth = AccumulateButtonGroupWidth(moduleActionWidth, ReadyButtonLabel, PrimaryButtonStyle);
            moduleActionWidth = AccumulateButtonGroupWidth(moduleActionWidth, InstallButtonLabel, PrimaryButtonStyle);
            DrawLocalArchiveImport(_snapshot);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            if (modules.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    "No package-requirements.json manifests were found " +
                    "in the project or installed Unity Architect packages.",
                    MessageType.Warning);
            }

            DrawFocusedModule(modules, moduleActionWidth);
            for (int index = 0; index < modules.Count; index++)
            {
                if (!string.Equals(modules[index].Module.Id, _focusedModuleId, System.StringComparison.Ordinal))
                {
                    DrawModule(modules[index], false, moduleActionWidth);
                }
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();

                using (new EditorGUI.DisabledScope(!CanUseSnapshot || _snapshot.Issues.Count > 0 || !_snapshot.AreRegistriesReady))
                {
                    if (CompactButton("Updates", ToolbarButtonWidth, "Check installed packages for compatible updates."))
                    {
                        UnityArchitectPackageInstaller.CheckForUpdates(_snapshot.CatalogModules);
                    }
                }

                using (new EditorGUI.DisabledScope(!UnityArchitectPackageInstaller.CanRefresh))
                {
                    if (CompactButton("Refresh", ToolbarButtonWidth, "Refresh package requirements and installed state."))
                    {
                        RefreshAll();
                    }
                }
            }
        }

        private void DrawLocalArchiveImport(UnityArchitectPackageSetupSnapshot snapshot)
        {
            if (!snapshot.HasMissingArchives || !IsSnapshotCurrent)
            {
                return;
            }

            using (new EditorGUILayout.VerticalScope(CardStyle))
            {
                EditorGUILayout.HelpBox(
                    "One or more provider SDK archives are missing. Select the downloaded SDK folder once; " +
                    "Package Setup will find, validate, and copy only the archives declared by imported module requirements.",
                    MessageType.Warning);

                using (new EditorGUI.DisabledScope(!CanUseSnapshot || snapshot.Issues.Count > 0))
                {
                    if (PrimaryButton("Import SDK Archives…") &&
                        UnityArchitectLocalArchiveImporter.TryImportMissingArchives(snapshot.CatalogModules, out string message))
                    {
                        ShowNotification(new GUIContent(message));
                        RefreshAll();
                    }
                }
            }

            EditorGUILayout.Space(ModuleSpacing);
        }

        private void DrawFocusedModule(IReadOnlyList<UnityArchitectPackageSetupSnapshot.ModuleState> modules, float moduleActionWidth)
        {
            if (string.IsNullOrEmpty(_focusedModuleId))
            {
                return;
            }

            for (int index = 0; index < modules.Count; index++)
            {
                if (string.Equals(modules[index].Module.Id, _focusedModuleId, System.StringComparison.Ordinal))
                {
                    DrawModule(modules[index], true, moduleActionWidth);
                    return;
                }
            }
        }

        private void DrawModule(UnityArchitectPackageSetupSnapshot.ModuleState state, bool focused, float moduleActionWidth)
        {
            UnityArchitectModulePackages module = state.Module;
            bool ready = state.IsReady;

            using (new EditorGUILayout.VerticalScope(CardStyle))
            {
                if (focused && !ready && IsSnapshotCurrent)
                {
                    EditorGUILayout.HelpBox("This imported module has missing external dependencies.", MessageType.Warning);
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(module.Name, SectionTitleStyle);

                    if (CompactButton("Manifest", 72f))
                    {
                        UnityEngine.Object manifest = AssetDatabase.LoadMainAssetAtPath(module.ManifestPath);
                        Selection.activeObject = manifest;
                        EditorGUIUtility.PingObject(manifest);
                    }
                }

                EditorGUILayout.LabelField(module.Description, EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.Space(3f);

                foreach (UnityArchitectPackageSetupSnapshot.RegistryState registry in state.Registries)
                {
                    DrawScopedRegistry(registry);
                }

                foreach (UnityArchitectPackageSetupSnapshot.RequirementState requirement in state.Requirements)
                {
                    DrawRequirement(requirement, IsSnapshotCurrent);
                }

                EditorGUILayout.Space(ModuleSpacing);
                using (
                    new EditorGUI.DisabledScope(
                        !CanUseSnapshot || ready || state.HasMissingArchives || state.HasConflict || _snapshot.Issues.Count > 0))
                {
                    string actionLabel = !IsSnapshotCurrent ? "Checking…" : ready ? ReadyButtonLabel : InstallButtonLabel;
                    if (PrimaryButton(actionLabel, moduleActionWidth))
                    {
                        UnityArchitectPackageInstaller.Install(module);
                    }
                }
            }
        }

        private static void DrawRequirement(UnityArchitectPackageSetupSnapshot.RequirementState state, bool snapshotAvailable)
        {
            UnityArchitectPackageRequirement requirement = state.Requirement;
            bool satisfied = snapshotAvailable && state.IsSatisfied;
            bool archiveMissing = snapshotAvailable && state.ArchiveMissing;
            bool conflict = state.HasConflict;

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(requirement.DisplayName, GUILayout.MinWidth(NameColumnWidth));

                string expected = $"Recommended · {requirement.Version}";
                EditorGUILayout.LabelField(expected, EditorStyles.miniLabel, GUILayout.Width(VersionColumnWidth));

                string status = DescribeRequirementStatus(state, snapshotAvailable, satisfied, archiveMissing, conflict);
                EditorGUILayout.LabelField(
                    status,
                    satisfied && !conflict
                        ? EditorStyles.miniLabel
                        : EditorStyles.boldLabel,
                    GUILayout.Width(VersionColumnWidth));
            }

            DrawRequirementSource(state);

            if (archiveMissing)
            {
                EditorGUILayout.HelpBox($"Add '{requirement.LocalArchivePath}' before installing this module.", MessageType.Error);
            }

            if (conflict)
            {
                EditorGUILayout.HelpBox(
                    $"'{requirement.PackageName}' conflicts with another " +
                    "module manifest. Align the recommended version and " +
                    "install identifier before installing.",
                    MessageType.Error);
            }
        }

        private static string DescribeRequirementStatus(UnityArchitectPackageSetupSnapshot.RequirementState state,
            bool snapshotAvailable, bool satisfied, bool archiveMissing, bool conflict)
        {
            if (conflict)
            {
                return "Conflict";
            }

            if (!snapshotAvailable || !state.HasInstalledSnapshot)
            {
                return "Checking…";
            }

            if (archiveMissing)
            {
                return "Archive missing";
            }

            if (!string.IsNullOrEmpty(state.InstalledVersion))
            {
                return satisfied
                    ? $"Ready · {state.InstalledVersion}"
                    : $"Installed · {state.InstalledVersion}";
            }

            return "Not installed";
        }

        private static void DrawRequirementSource(UnityArchitectPackageSetupSnapshot.RequirementState state)
        {
            UnityArchitectPackageRequirement requirement = state.Requirement;
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(NameColumnWidth);
                string source = requirement.Source == UnityArchitectPackageSource.Registry
                    ? "Registry"
                    : "Manifest-managed source";

                if (!string.IsNullOrEmpty(state.LatestVersion))
                {
                    source += $" · Latest compatible {state.LatestVersion}";
                }

                EditorGUILayout.LabelField(source, EditorStyles.miniLabel);

                if (!string.IsNullOrEmpty(requirement.ReleasePageUrl) && CompactButton("Releases", 66f))
                {
                    Application.OpenURL(requirement.ReleasePageUrl);
                }
            }
        }

        private static void DrawScopedRegistry(UnityArchitectPackageSetupSnapshot.RegistryState state)
        {
            UnityArchitectScopedRegistryRequirement registry = state.Requirement;
            UnityArchitectScopedRegistryStatus status = state.Status;

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"Registry · {registry.Name}", GUILayout.MinWidth(NameColumnWidth));
                EditorGUILayout.LabelField(registry.Url, EditorStyles.miniLabel, GUILayout.MinWidth(RegistryUrlColumnWidth));
                EditorGUILayout.LabelField(
                    status.IsReady ? "Ready" : "Needs setup",
                    status.IsReady
                        ? EditorStyles.miniLabel
                        : EditorStyles.boldLabel,
                    GUILayout.Width(VersionColumnWidth));
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(NameColumnWidth);
                EditorGUILayout.LabelField("Scopes · " + string.Join(", ", registry.Scopes), EditorStyles.miniLabel);
            }

            if (!status.IsReady)
            {
                EditorGUILayout.HelpBox(status.Message, status.CanRepair ? MessageType.Warning : MessageType.Error);
            }
        }

        private static void DrawCatalogIssues(IReadOnlyList<string> issues)
        {
            for (int index = 0; index < issues.Count; index++)
            {
                EditorGUILayout.HelpBox(issues[index], MessageType.Error);
            }
        }
    }
}
