using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;

namespace UnityArchitect.Editor.PackageManagement
{
    public sealed class UnityArchitectPackageSetupWindow : EditorWindow
    {
        private Vector2 _scroll;
        [SerializeField]
        private string _focusedModuleId = string.Empty;
        private bool _catalogRefreshScheduled;

        [MenuItem("Tools/Unity Architect/Package Setup")]
        public static void Open()
        {
            Open(string.Empty);
        }

        public static void Open(string moduleId)
        {
            UnityArchitectPackageSetupWindow window =
                GetWindow<UnityArchitectPackageSetupWindow>();
            window.titleContent = new GUIContent("Package Setup");
            window.minSize = new Vector2(620f, 420f);
            window._focusedModuleId = moduleId ?? string.Empty;
            window._scroll = Vector2.zero;
            window.Show();
            window.Focus();
            window.Repaint();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Package Setup");
            minSize = new Vector2(620f, 420f);
            UnityArchitectPackageInstaller.Changed += Repaint;
            EditorApplication.projectChanged += HandleProjectChanged;
            Events.registeredPackages += HandleRegisteredPackages;
            UnityArchitectPackageCatalog.Refresh();
            UnityArchitectPackageInstaller.Refresh();
        }

        private void OnDisable()
        {
            UnityArchitectPackageInstaller.Changed -= Repaint;
            EditorApplication.projectChanged -= HandleProjectChanged;
            Events.registeredPackages -= HandleRegisteredPackages;
            EditorApplication.delayCall -= RefreshCatalogAfterProjectChanged;
            _catalogRefreshScheduled = false;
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
            Repaint();
        }

        private void HandleRegisteredPackages(
            PackageRegistrationEventArgs packageChanges)
        {
            UnityArchitectPackageCatalog.Refresh();
            UnityArchitectPackageInstaller.Refresh();
            Repaint();
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField(
                "Unity Architect Package Setup",
                EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Install only the external packages required by the " +
                "modules this project uses. Each module owns its package " +
                "requirements; this window discovers, validates, and " +
                "deduplicates them.",
                MessageType.Info);

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.HelpBox(
                    UnityArchitectPackageInstaller.Status,
                    UnityArchitectPackageInstaller.IsBusy
                        ? MessageType.Info
                        : MessageType.None);

                using (new EditorGUI.DisabledScope(
                           UnityArchitectPackageInstaller.IsBusy ||
                           UnityArchitectPackageCatalog.Issues.Count > 0 ||
                           !AreScopedRegistriesReady(
                               UnityArchitectPackageCatalog.Modules)))
                {
                    if (GUILayout.Button(
                            "Check Updates",
                            GUILayout.Width(110f),
                            GUILayout.Height(38f)))
                    {
                        UnityArchitectPackageInstaller.CheckForUpdates(
                            UnityArchitectPackageCatalog.Modules);
                    }
                }

                using (new EditorGUI.DisabledScope(
                           UnityArchitectPackageInstaller.IsBusy))
                {
                    if (GUILayout.Button(
                            "Refresh",
                            GUILayout.Width(100f),
                            GUILayout.Height(38f)))
                    {
                        UnityArchitectPackageCatalog.Refresh();
                        UnityArchitectPackageInstaller.Refresh();
                    }
                }
            }

            EditorGUILayout.Space(6f);
            DrawCatalogIssues();

            IReadOnlyList<UnityArchitectModulePackages> modules =
                UnityArchitectPackageCatalog.Modules;
            DrawLocalArchiveImport(modules);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            if (modules.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    "No package-requirements.json manifests were found " +
                    "in the project or installed Unity Architect packages.",
                    MessageType.Warning);
            }

            DrawFocusedModule(modules);
            for (int index = 0; index < modules.Count; index++)
            {
                if (!string.Equals(
                        modules[index].Id,
                        _focusedModuleId,
                        System.StringComparison.Ordinal))
                {
                    DrawModule(modules[index], false);
                }
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawLocalArchiveImport(
            IReadOnlyList<UnityArchitectModulePackages> modules)
        {
            if (!UnityArchitectLocalArchiveImporter
                    .HasMissingArchives(modules))
            {
                return;
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.HelpBox(
                    "One or more provider SDK archives are missing. " +
                    "Select the downloaded SDK folder once; Package Setup " +
                    "will find, validate, and copy only the archives " +
                    "declared by imported module requirements.",
                    MessageType.Warning);

                using (new EditorGUI.DisabledScope(
                           UnityArchitectPackageInstaller.IsBusy ||
                           EditorApplication.isPlayingOrWillChangePlaymode ||
                           EditorApplication.isCompiling ||
                           EditorApplication.isUpdating))
                {
                    if (GUILayout.Button(
                            "Import SDK Archives…",
                            GUILayout.Height(28f)) &&
                        UnityArchitectLocalArchiveImporter
                            .TryImportMissingArchives(
                                modules,
                                out string message))
                    {
                        ShowNotification(new GUIContent(message));
                        UnityArchitectPackageCatalog.Refresh();
                        UnityArchitectPackageInstaller.Refresh();
                        Repaint();
                    }
                }
            }

            EditorGUILayout.Space(4f);
        }

        private void DrawFocusedModule(
            IReadOnlyList<UnityArchitectModulePackages> modules)
        {
            if (string.IsNullOrEmpty(_focusedModuleId))
            {
                return;
            }

            for (int index = 0; index < modules.Count; index++)
            {
                if (string.Equals(
                        modules[index].Id,
                        _focusedModuleId,
                        System.StringComparison.Ordinal))
                {
                    DrawModule(modules[index], true);
                    return;
                }
            }
        }

        private static void DrawModule(
            UnityArchitectModulePackages module,
            bool focused)
        {
            bool ready = true;
            bool archiveMissing = false;
            bool conflict = false;

            for (int index = 0;
                 index < module.ScopedRegistries.Length;
                 index++)
            {
                UnityArchitectScopedRegistryStatus registryStatus =
                    UnityArchitectScopedRegistryManifest.Inspect(
                        module.ScopedRegistries[index]);
                ready &= registryStatus.IsReady;
                conflict |= !registryStatus.IsReady &&
                            !registryStatus.CanRepair;
            }

            for (int index = 0;
                 index < module.Requirements.Length;
                 index++)
            {
                UnityArchitectPackageRequirement requirement =
                    module.Requirements[index];
                bool satisfied =
                    UnityArchitectPackageInstaller.IsSatisfied(requirement);
                ready &= satisfied;
                archiveMissing |= !satisfied &&
                                  requirement.RequiresLocalArchive &&
                                  !File.Exists(
                                      requirement.LocalArchiveFullPath);
                conflict |= UnityArchitectPackageCatalog.HasConflict(
                    requirement);
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (focused && !ready)
                {
                    EditorGUILayout.HelpBox(
                        "This imported module has missing external " +
                        "dependencies.",
                        MessageType.Warning);
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(
                        module.Name,
                        EditorStyles.boldLabel);

                    if (GUILayout.Button(
                            "Manifest",
                            EditorStyles.miniButton,
                            GUILayout.Width(72f)))
                    {
                        UnityEngine.Object manifest =
                            AssetDatabase.LoadMainAssetAtPath(
                                module.ManifestPath);
                        Selection.activeObject = manifest;
                        EditorGUIUtility.PingObject(manifest);
                    }
                }

                EditorGUILayout.LabelField(
                    module.Description,
                    EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.Space(3f);

                for (int index = 0;
                     index < module.ScopedRegistries.Length;
                     index++)
                {
                    DrawScopedRegistry(module.ScopedRegistries[index]);
                }

                for (int index = 0;
                     index < module.Requirements.Length;
                     index++)
                {
                    UnityArchitectPackageRequirement requirement =
                        module.Requirements[index];
                bool satisfied =
                    UnityArchitectPackageInstaller.IsSatisfied(requirement);
                bool missing = !satisfied &&
                               requirement.RequiresLocalArchive &&
                               !File.Exists(
                                   requirement.LocalArchiveFullPath);

                    DrawRequirement(requirement, satisfied, missing);
                }

                EditorGUILayout.Space(4f);
                using (new EditorGUI.DisabledScope(
                           ready ||
                           archiveMissing ||
                           conflict ||
                           UnityArchitectPackageCatalog.Issues.Count > 0 ||
                           UnityArchitectPackageInstaller.IsBusy ||
                           EditorApplication.isPlayingOrWillChangePlaymode ||
                           EditorApplication.isCompiling ||
                           EditorApplication.isUpdating))
                {
                    if (GUILayout.Button(
                            ready
                                ? "Requirements Ready"
                                : "Install / Update to Recommended",
                            GUILayout.Height(30f)))
                    {
                        UnityArchitectPackageInstaller.Install(module);
                    }
                }
            }
        }

        private static void DrawRequirement(
            UnityArchitectPackageRequirement requirement,
            bool satisfied,
            bool archiveMissing)
        {
            bool conflict = UnityArchitectPackageCatalog.HasConflict(
                requirement);

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(
                    requirement.DisplayName,
                    GUILayout.MinWidth(180f));

                string expected = $"Recommended · {requirement.Version}";
                EditorGUILayout.LabelField(
                    expected,
                    EditorStyles.miniLabel,
                    GUILayout.Width(150f));

                string status;
                if (conflict)
                {
                    status = "Conflict";
                }
                else if (archiveMissing)
                {
                    status = "Archive missing";
                }
                else if (UnityArchitectPackageInstaller.TryGetInstalledVersion(
                             requirement.PackageName,
                             out string installed))
                {
                    status = satisfied
                        ? $"Ready · {installed}"
                        : $"Installed · {installed}";
                }
                else
                {
                    status = "Not installed";
                }

                EditorGUILayout.LabelField(
                    status,
                    satisfied && !conflict
                        ? EditorStyles.miniLabel
                        : EditorStyles.boldLabel,
                    GUILayout.Width(150f));
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(180f);
                string source = requirement.Source ==
                                UnityArchitectPackageSource.Registry
                    ? "Registry"
                    : "Manifest-managed source";

                if (UnityArchitectPackageInstaller.TryGetLatestVersion(
                        requirement.PackageName,
                        out string latest))
                {
                    source += $" · Latest compatible {latest}";
                }

                EditorGUILayout.LabelField(
                    source,
                    EditorStyles.miniLabel);

                if (!string.IsNullOrEmpty(requirement.ReleasePageUrl) &&
                    GUILayout.Button(
                        "Releases",
                        EditorStyles.miniButton,
                        GUILayout.Width(66f)))
                {
                    Application.OpenURL(requirement.ReleasePageUrl);
                }
            }

            if (archiveMissing)
            {
                EditorGUILayout.HelpBox(
                    $"Add '{requirement.LocalArchivePath}' before " +
                    "installing this module.",
                    MessageType.Error);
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

        private static void DrawScopedRegistry(
            UnityArchitectScopedRegistryRequirement registry)
        {
            UnityArchitectScopedRegistryStatus status =
                UnityArchitectScopedRegistryManifest.Inspect(registry);

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(
                    $"Registry · {registry.Name}",
                    GUILayout.MinWidth(180f));
                EditorGUILayout.LabelField(
                    registry.Url,
                    EditorStyles.miniLabel,
                    GUILayout.MinWidth(220f));
                EditorGUILayout.LabelField(
                    status.IsReady ? "Ready" : "Needs setup",
                    status.IsReady
                        ? EditorStyles.miniLabel
                        : EditorStyles.boldLabel,
                    GUILayout.Width(150f));
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(180f);
                EditorGUILayout.LabelField(
                    "Scopes · " + string.Join(", ", registry.Scopes),
                    EditorStyles.miniLabel);
            }

            if (!status.IsReady)
            {
                EditorGUILayout.HelpBox(
                    status.Message,
                    status.CanRepair
                        ? MessageType.Warning
                        : MessageType.Error);
            }
        }

        private static bool AreScopedRegistriesReady(
            IReadOnlyList<UnityArchitectModulePackages> modules)
        {
            for (int moduleIndex = 0;
                 moduleIndex < modules.Count;
                 moduleIndex++)
            {
                UnityArchitectScopedRegistryRequirement[] registries =
                    modules[moduleIndex].ScopedRegistries;
                for (int index = 0; index < registries.Length; index++)
                {
                    if (!UnityArchitectScopedRegistryManifest
                            .Inspect(registries[index])
                            .IsReady)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static void DrawCatalogIssues()
        {
            IReadOnlyList<string> issues =
                UnityArchitectPackageCatalog.Issues;

            for (int index = 0; index < issues.Count; index++)
            {
                EditorGUILayout.HelpBox(issues[index], MessageType.Error);
            }
        }
    }
}
