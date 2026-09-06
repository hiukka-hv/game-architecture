using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;

namespace UnityArchitect.Editor.PackageManagement
{
    public sealed class UnityArchitectPackageSetupWindow : EditorWindow
    {
        private const float OuterPadding = 8f;
        private const float SectionSpacing = 6f;
        private const float ControlHeight = 20f;
        private const float PrimaryActionHeight = 26f;
        private const float ButtonHorizontalPadding = 14f;

        private static readonly GUILayoutOption[] EmptyOptions =
            Array.Empty<GUILayoutOption>();
        private static readonly GUIContent SharedButtonContent =
            new GUIContent();

        private static GUIStyle _pageTitleStyle;
        private static GUIStyle _sectionTitleStyle;
        private static GUIStyle _compactButtonStyle;
        private static GUIStyle _primaryButtonStyle;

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
            EditorGUILayout.Space(OuterPadding);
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

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();

                using (new EditorGUI.DisabledScope(
                           UnityArchitectPackageInstaller.IsBusy ||
                           UnityArchitectPackageCatalog.Issues.Count > 0 ||
                           !AreScopedRegistriesReady(
                               UnityArchitectPackageCatalog.Modules)))
                {
                    if (CompactButton(
                            "Updates",
                            88f,
                            "Check installed packages for compatible updates."))
                    {
                        UnityArchitectPackageInstaller.CheckForUpdates(
                            UnityArchitectPackageCatalog.Modules);
                    }
                }

                using (new EditorGUI.DisabledScope(
                           UnityArchitectPackageInstaller.IsBusy))
                {
                    if (CompactButton(
                            "Refresh",
                            88f,
                            "Refresh package requirements and installed state."))
                    {
                        UnityArchitectPackageCatalog.Refresh();
                        UnityArchitectPackageInstaller.Refresh();
                    }
                }
            }

            EditorGUILayout.Space(SectionSpacing);
            DrawCatalogIssues();

            IReadOnlyList<UnityArchitectModulePackages> modules =
                UnityArchitectPackageCatalog.Modules;
            float moduleActionWidth = 0f;
            moduleActionWidth = AccumulateButtonGroupWidth(
                moduleActionWidth,
                "Requirements Ready",
                PrimaryButtonStyle);
            moduleActionWidth = AccumulateButtonGroupWidth(
                moduleActionWidth,
                "Install / Update to Recommended",
                PrimaryButtonStyle);
            DrawLocalArchiveImport(modules);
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
                if (!string.Equals(
                        modules[index].Id,
                        _focusedModuleId,
                        System.StringComparison.Ordinal))
                {
                    DrawModule(
                        modules[index],
                        false,
                        moduleActionWidth);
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
                    if (PrimaryButton("Import SDK Archives…") &&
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
            IReadOnlyList<UnityArchitectModulePackages> modules,
            float moduleActionWidth)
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
                    DrawModule(
                        modules[index],
                        true,
                        moduleActionWidth);
                    return;
                }
            }
        }

        private static void DrawModule(
            UnityArchitectModulePackages module,
            bool focused,
            float moduleActionWidth)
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
                        SectionTitleStyle);

                    if (CompactButton("Manifest", 72f))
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
                    if (PrimaryButton(
                            ready
                                ? "Requirements Ready"
                                : "Install / Update to Recommended",
                            moduleActionWidth))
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
                    CompactButton("Releases", 66f))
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

        private static void DrawPageHeader(
            string title,
            string description)
        {
            EditorGUILayout.LabelField(title, PageTitleStyle);
            EditorGUILayout.LabelField(
                description,
                EditorStyles.wordWrappedMiniLabel);
        }

        private static bool CompactButton(
            string label,
            float minimumWidth,
            string tooltip = null)
        {
            SetButtonContent(label, tooltip);
            GUIStyle style = CompactButtonStyle;
            float width = MeasureButtonWidth(
                SharedButtonContent,
                style,
                minimumWidth);
            Rect position = GUILayoutUtility.GetRect(
                width,
                width,
                ControlHeight,
                ControlHeight,
                style,
                EmptyOptions);
            return GUI.Button(position, SharedButtonContent, style);
        }

        private static bool PrimaryButton(
            string label,
            float width = 0f)
        {
            SetButtonContent(label, null);
            GUIStyle style = PrimaryButtonStyle;
            float resolvedWidth = MeasureButtonWidth(
                SharedButtonContent,
                style,
                width);
            Rect position = GUILayoutUtility.GetRect(
                resolvedWidth,
                resolvedWidth,
                PrimaryActionHeight,
                PrimaryActionHeight,
                style,
                EmptyOptions);
            return GUI.Button(position, SharedButtonContent, style);
        }

        private static float MeasureButtonWidth(
            GUIContent content,
            GUIStyle style,
            float minimumWidth)
        {
            return Mathf.Max(
                Mathf.Max(0f, minimumWidth),
                style.CalcSize(content).x + ButtonHorizontalPadding);
        }

        private static float AccumulateButtonGroupWidth(
            float currentWidth,
            string label,
            GUIStyle style,
            float minimumWidth = 0f)
        {
            SetButtonContent(label, null);
            return Mathf.Max(
                currentWidth,
                MeasureButtonWidth(
                    SharedButtonContent,
                    style,
                    minimumWidth));
        }

        private static void SetButtonContent(
            string label,
            string tooltip)
        {
            SharedButtonContent.text = label ?? string.Empty;
            SharedButtonContent.tooltip = tooltip ?? string.Empty;
            SharedButtonContent.image = null;
        }

        private static GUIStyle PageTitleStyle =>
            _pageTitleStyle ??= new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 14,
                margin = new RectOffset(0, 0, 0, 1)
            };

        private static GUIStyle SectionTitleStyle =>
            _sectionTitleStyle ??= new GUIStyle(EditorStyles.boldLabel)
            {
                margin = new RectOffset(0, 0, 1, 2)
            };

        private static GUIStyle CompactButtonStyle =>
            _compactButtonStyle ??= new GUIStyle(EditorStyles.miniButton)
            {
                fixedHeight = ControlHeight,
                stretchWidth = false,
                stretchHeight = false
            };

        private static GUIStyle PrimaryButtonStyle =>
            _primaryButtonStyle ??= new GUIStyle(GUI.skin.button)
            {
                fixedHeight = PrimaryActionHeight,
                stretchWidth = false,
                stretchHeight = false
            };
    }
}
