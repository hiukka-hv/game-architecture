using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace UnityArchitect.Editor.PackageManagement
{
    /// <summary>
    /// Drives Unity Package Manager requests that inspect, install, verify, and update-check module package requirements.
    /// </summary>
    [InitializeOnLoad]
    internal static partial class UnityArchitectPackageInstaller
    {
        private const string StatusKey = "UnityArchitect.PackageSetup.Status";

        private static readonly Dictionary<string, string>
            InstalledVersions = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string>
            LatestVersions = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Queue<string> SearchQueue = new Queue<string>();

        private static ListRequest _listRequest;
        private static AddRequest _addRequest;
        private static UnityArchitectQueuedPackage? _packageAwaitingVerification;
        private static SearchRequest _searchRequest;
        private static bool _waitingForRegistryResolve;
        private static int _registryStableFrames;
        private static bool _hasInstalledPackageSnapshot;
        private static int _installedPackageSnapshotVersion;

        public static event Action Changed;

        public static bool HasActiveRequest =>
            _listRequest != null || _addRequest != null || _searchRequest != null || _waitingForRegistryResolve;

        public static bool HasPendingQueue => UnityArchitectPackageInstallationQueue.HasPending;

        public static bool IsBusy => HasActiveRequest || HasPendingQueue;

        public static bool IsEditorAvailable =>
            !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !EditorApplication.isUpdating;

        public static bool CanRefresh => !HasActiveRequest && IsEditorAvailable;

        public static bool HasInstalledPackageSnapshot =>
            _hasInstalledPackageSnapshot;

        public static int InstalledPackageSnapshotVersion =>
            _installedPackageSnapshotVersion;

        public static string Status =>
            SessionState.GetString(StatusKey, "Inspect package requirements, then install only the modules this project uses.");

        public static bool TryGetInstalledVersion(string packageName, out string version)
        {
            return InstalledVersions.TryGetValue(packageName, out version);
        }

        public static bool TryGetLatestVersion(string packageName, out string version)
        {
            return LatestVersions.TryGetValue(packageName, out version);
        }

        public static void Refresh()
        {
            if (!CanRefresh)
            {
                return;
            }

            _hasInstalledPackageSnapshot = false;
            SetStatus("Refreshing installed packages…");
            _listRequest = Client.List(true, true);
            EnsureUpdate();
        }

        internal static bool TryRefreshFromRegisteredPackages(out string failure)
        {
            try
            {
                UnityEditor.PackageManager.PackageInfo[] packages = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages();
                ApplyInstalledPackageSnapshot(packages);
                Changed?.Invoke();
                failure = null;
                return true;
            }
            catch (Exception exception)
            {
                _hasInstalledPackageSnapshot = false;
                failure = exception.Message;
                return false;
            }
        }

        public static void Install(UnityArchitectModulePackages module)
        {
            if (module == null)
            {
                throw new ArgumentNullException(nameof(module));
            }

            if (!CanStartInstall() || !ValidateCurrentModule(module) || !TryConfirmScopedRegistries(module, out byte[] reviewedBytes))
            {
                return;
            }

            if (IsBusy || !IsEditorAvailable || !HasInstalledPackageSnapshot || !ValidateCurrentModule(module))
            {
                return;
            }

            if (!TryBuildInstallQueue(module, out List<UnityArchitectQueuedPackage> queue))
            {
                return;
            }

            if (!UnityArchitectScopedRegistryManifest.TryEnsure(
                    module.ScopedRegistries, reviewedBytes, out bool registryChanged, out string registryError))
            {
                SetStatus("Scoped registry configuration failed: " + registryError);
                return;
            }

            if (queue.Count == 0 && !registryChanged)
            {
                SetStatus($"{module.Name} requirements are already ready.");
                return;
            }

            UnityArchitectPackageInstallationQueue.Write(queue);

            if (registryChanged)
            {
                BeginWaitingForRegistryResolve(module);
                return;
            }

            SetStatus($"Queued package requirements for {module.Name}.");

            if (_listRequest == null && _addRequest == null)
            {
                Refresh();
            }
        }

        private static bool CanStartInstall()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                SetStatus("Package installation is unavailable while Unity is playing, compiling, or updating.");
                return false;
            }

            if (IsBusy)
            {
                return false;
            }

            if (!HasInstalledPackageSnapshot)
            {
                SetStatus("Refresh installed package state before installing requirements.");
                return false;
            }

            return true;
        }

        private static bool TryConfirmScopedRegistries(UnityArchitectModulePackages module, out byte[] reviewedBytes)
        {
            if (!UnityArchitectScopedRegistryManifest.TryBuildConfirmation(module.ScopedRegistries, out string confirmation,
                    out reviewedBytes, out string reviewError))
            {
                SetStatus(reviewError);
                return false;
            }

            if (string.IsNullOrEmpty(confirmation))
            {
                return true;
            }

            if (Application.isBatchMode)
            {
                SetStatus("Scoped registry changes require explicit review and cannot be confirmed in batch mode.");
                return false;
            }

            if (!EditorUtility.DisplayDialog("Configure Scoped Registries", confirmation, "Configure and Continue", "Cancel"))
            {
                SetStatus("Scoped registry setup was cancelled.");
                return false;
            }

            return true;
        }

        private static bool TryBuildInstallQueue(UnityArchitectModulePackages module, out List<UnityArchitectQueuedPackage> queue)
        {
            queue = new List<UnityArchitectQueuedPackage>();
            var queuedNames = new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < module.Requirements.Length; index++)
            {
                UnityArchitectPackageRequirement requirement = module.Requirements[index];

                if (UnityArchitectPackageCatalog.HasConflict(requirement))
                {
                    SetStatus($"Resolve the version conflict for '{requirement.PackageName}' before installing.");
                    return false;
                }

                if (IsSatisfied(requirement) || queuedNames.Contains(requirement.PackageName))
                {
                    continue;
                }

                if (requirement.RequiresLocalArchive && !File.Exists(requirement.LocalArchiveFullPath))
                {
                    SetStatus(
                        $"Cannot install {requirement.DisplayName}: local " +
                        $"archive '{requirement.LocalArchivePath}' is " +
                        "missing.");
                    return false;
                }

                queue.Add(
                    new UnityArchitectQueuedPackage(
                        requirement.PackageName,
                        requirement.DisplayName,
                        requirement.Version,
                        requirement.InstallIdentifier,
                        requirement.Source));
                queuedNames.Add(requirement.PackageName);
            }

            return true;
        }

        private static void BeginWaitingForRegistryResolve(UnityArchitectModulePackages module)
        {
            _hasInstalledPackageSnapshot = false;
            SetStatus(
                $"Configured scoped registries for {module.Name}. " +
                "Waiting for Unity Package Manager to resolve before " +
                "installing packages…");
            Client.Resolve();
            ScheduleRefreshAfterRegistryChange();
        }

        private static bool ValidateCurrentModule(UnityArchitectModulePackages reviewed)
        {
            UnityArchitectPackageCatalog.Refresh();
            if (UnityArchitectPackageCatalog.Issues.Count > 0)
            {
                SetStatus("Resolve package requirements manifest issues before installing packages.");
                return false;
            }

            UnityArchitectModulePackages current = UnityArchitectPackageCatalog.Modules.FirstOrDefault(module => module.Id == reviewed.Id);
            if (current == null || current.Requirements.Length != reviewed.Requirements.Length ||
                current.ScopedRegistries.Length != reviewed.ScopedRegistries.Length)
            {
                SetStatus("Module requirements changed. Refresh and review them before installing.");
                return false;
            }

            for (int index = 0; index < current.Requirements.Length; index++)
            {
                UnityArchitectPackageRequirement left = current.Requirements[index];
                UnityArchitectPackageRequirement right = reviewed.Requirements[index];
                if (!UnityArchitectPackageVersionPolicy.HasSameRecommendation(left, right) ||
                    !string.Equals(left.CompatibilityGroup, right.CompatibilityGroup, StringComparison.Ordinal))
                {
                    SetStatus("Module package recommendations changed. Refresh and review them before installing.");
                    return false;
                }
            }

            for (int index = 0; index < current.ScopedRegistries.Length; index++)
            {
                UnityArchitectScopedRegistryRequirement left = current.ScopedRegistries[index];
                UnityArchitectScopedRegistryRequirement right = reviewed.ScopedRegistries[index];
                if (!string.Equals(left.Name, right.Name, StringComparison.Ordinal) ||
                    !string.Equals(left.Url, right.Url, StringComparison.Ordinal) ||
                    !left.Scopes.SequenceEqual(right.Scopes, StringComparer.Ordinal))
                {
                    SetStatus("Module registry requirements changed. Refresh and review them before installing.");
                    return false;
                }
            }

            return true;
        }

        public static void CheckForUpdates(IReadOnlyList<UnityArchitectModulePackages> modules)
        {
            if (modules == null)
            {
                throw new ArgumentNullException(nameof(modules));
            }

            if (IsBusy || !IsEditorAvailable || !HasInstalledPackageSnapshot)
            {
                return;
            }

            LatestVersions.Clear();
            SearchQueue.Clear();
            var packageNames = new SortedSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < modules.Count; index++)
            {
                UnityArchitectPackageRequirement[] requirements = modules[index].Requirements;
                for (int packageIndex = 0; packageIndex < requirements.Length; packageIndex++)
                {
                    UnityArchitectPackageRequirement requirement = requirements[packageIndex];
                    if (requirement.SupportsOnlineVersionCheck)
                    {
                        packageNames.Add(requirement.PackageName);
                    }
                }
            }

            foreach (string packageName in packageNames)
            {
                SearchQueue.Enqueue(packageName);
            }

            if (SearchQueue.Count == 0)
            {
                SetStatus("No registry packages support an online update check.");
                return;
            }

            SetStatus("Checking compatible package updates…");
            ContinueSearch();
        }

        public static bool IsSatisfied(UnityArchitectPackageRequirement requirement)
        {
            if (!TryGetInstalledVersion(requirement.PackageName, out string installed))
            {
                return false;
            }

            return UnityArchitectPackageVersionPolicy.IsInstalledVersionSatisfied(requirement, installed);
        }

        private static void Stop()
        {
            EditorApplication.update -= Poll;
            EditorApplication.update -= WaitForRegistryResolve;
            _waitingForRegistryResolve = false;
            _registryStableFrames = 0;
            _packageAwaitingVerification = null;
            Changed?.Invoke();
        }

        private static void SetStatus(string status)
        {
            SessionState.SetString(StatusKey, status ?? string.Empty);
            Changed?.Invoke();
        }
    }
}
