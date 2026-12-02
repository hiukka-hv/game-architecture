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
    [InitializeOnLoad]
    internal static class UnityArchitectPackageInstaller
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

            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                SetStatus("Package installation is unavailable while Unity is playing, compiling, or updating.");
                return;
            }

            if (IsBusy)
            {
                return;
            }

            if (!HasInstalledPackageSnapshot)
            {
                SetStatus("Refresh installed package state before installing requirements.");
                return;
            }

            if (!ValidateCurrentModule(module))
            {
                return;
            }

            if (!UnityArchitectScopedRegistryManifest.TryBuildConfirmation(module.ScopedRegistries, out string confirmation,
                    out byte[] reviewedBytes, out string reviewError))
            {
                SetStatus(reviewError);
                return;
            }

            if (!string.IsNullOrEmpty(confirmation))
            {
                if (Application.isBatchMode)
                {
                    SetStatus("Scoped registry changes require explicit review and cannot be confirmed in batch mode.");
                    return;
                }

                if (!EditorUtility.DisplayDialog("Configure Scoped Registries", confirmation, "Configure and Continue", "Cancel"))
                {
                    SetStatus("Scoped registry setup was cancelled.");
                    return;
                }
            }

            if (IsBusy || !IsEditorAvailable || !HasInstalledPackageSnapshot || !ValidateCurrentModule(module))
            {
                return;
            }

            var queue = new List<UnityArchitectQueuedPackage>();
            var queuedNames = new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < module.Requirements.Length; index++)
            {
                UnityArchitectPackageRequirement requirement = module.Requirements[index];

                if (UnityArchitectPackageCatalog.HasConflict(requirement))
                {
                    SetStatus($"Resolve the version conflict for '{requirement.PackageName}' before installing.");
                    return;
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
                    return;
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

            if (!UnityArchitectScopedRegistryManifest.TryEnsure(module.ScopedRegistries, reviewedBytes, out bool registryChanged, out string registryError))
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
                _hasInstalledPackageSnapshot = false;
                SetStatus(
                    $"Configured scoped registries for {module.Name}. " +
                    "Waiting for Unity Package Manager to resolve before " +
                    "installing packages…");
                Client.Resolve();
                ScheduleRefreshAfterRegistryChange();
                return;
            }

            SetStatus($"Queued package requirements for {module.Name}.");

            if (_listRequest == null && _addRequest == null)
            {
                Refresh();
            }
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

        private static void ScheduleRefreshAfterRegistryChange()
        {
            _waitingForRegistryResolve = true;
            _registryStableFrames = 0;
            EditorApplication.update -= WaitForRegistryResolve;
            EditorApplication.update += WaitForRegistryResolve;
        }

        private static void WaitForRegistryResolve()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                _registryStableFrames = 0;
                return;
            }

            _registryStableFrames++;
            if (_registryStableFrames < 2)
            {
                return;
            }

            EditorApplication.update -= WaitForRegistryResolve;
            _waitingForRegistryResolve = false;
            _registryStableFrames = 0;
            Refresh();
        }

        private static void EnsureUpdate()
        {
            EditorApplication.update -= Poll;
            EditorApplication.update += Poll;
        }

        private static void Poll()
        {
            if (_listRequest != null)
            {
                if (!_listRequest.IsCompleted)
                {
                    return;
                }

                CompleteList();
                return;
            }

            if (_addRequest != null)
            {
                if (!_addRequest.IsCompleted)
                {
                    return;
                }

                CompleteAdd();
                return;
            }

            if (_searchRequest != null)
            {
                if (!_searchRequest.IsCompleted)
                {
                    return;
                }

                CompleteSearch();
                return;
            }

            EditorApplication.update -= Poll;
        }

        private static void CompleteList()
        {
            ListRequest request = _listRequest;
            _listRequest = null;

            if (request.Status != StatusCode.Success)
            {
                _hasInstalledPackageSnapshot = false;
                UnityArchitectPackageInstallationQueue.Clear();
                SetStatus("Could not inspect installed packages: " + request.Error?.message);
                Stop();
                return;
            }

            ApplyInstalledPackageSnapshot(request.Result);
            Changed?.Invoke();
            ContinueQueue();
        }

        private static void ApplyInstalledPackageSnapshot(IEnumerable<UnityEditor.PackageManager.PackageInfo> packages)
        {
            InstalledVersions.Clear();
            foreach (UnityEditor.PackageManager.PackageInfo package in packages)
            {
                InstalledVersions[package.name] = package.version;
            }

            _hasInstalledPackageSnapshot = true;
            _installedPackageSnapshotVersion++;
        }

        private static void CompleteAdd()
        {
            AddRequest request = _addRequest;
            _addRequest = null;

            if (request.Status != StatusCode.Success)
            {
                UnityArchitectPackageInstallationQueue.Clear();
                SetStatus("Package installation failed: " + request.Error?.message);
                Stop();
                return;
            }

            if (!_packageAwaitingVerification.HasValue)
            {
                FailQueueVerification("Add completed without a tracked package.");
                return;
            }

            UnityArchitectQueuedPackage package = _packageAwaitingVerification.Value;
            if (request.Result == null || !string.Equals(request.Result.name, package.Name, StringComparison.Ordinal) ||
                !UnityArchitectPackageVersionPolicy.IsInstalledVersionSatisfied(
                    package.Source,
                    package.Name,
                    package.Identifier,
                    request.Result.version,
                    package.Version))
            {
                FailQueueVerification($"Add result did not satisfy '{package.Name}'. Refresh and review installed packages.");
                return;
            }

            Client.Resolve();
            _hasInstalledPackageSnapshot = false;
            SetStatus($"Verifying installed package {package.DisplayName}…");
            _listRequest = Client.List(true, true);
            EnsureUpdate();
        }

        private static void ContinueQueue()
        {
            if (!TryReadQueue(out List<UnityArchitectQueuedPackage> queue))
            {
                return;
            }

            bool hadQueuedPackages = queue.Count > 0;
            if (_packageAwaitingVerification.HasValue)
            {
                UnityArchitectQueuedPackage expected = _packageAwaitingVerification.Value;
                if (queue.Count == 0 || !SameQueuedPackage(queue[0], expected) || !IsQueuedPackageSatisfied(expected))
                {
                    FailQueueVerification($"Installed snapshot did not verify '{expected.Name}'. Refresh and review before retrying.");
                    return;
                }

                _packageAwaitingVerification = null;
            }

            while (queue.Count > 0 && IsQueuedPackageSatisfied(queue[0]))
            {
                queue.RemoveAt(0);
            }

            UnityArchitectPackageInstallationQueue.Write(queue);
            if (queue.Count == 0)
            {
                SetStatus(hadQueuedPackages ? "Queued package requirements verified." : "Installed package state refreshed.");
                Stop();
                return;
            }

            UnityArchitectQueuedPackage package = queue[0];
            if (!IsEditorAvailable)
            {
                SetStatus("Installation queue is waiting. Refresh when the Editor is ready.");
                Stop();
                return;
            }

            if (!CanInstallQueuedPackage(package))
            {
                FailQueueVerification(
                    $"Current archive or registry requirements for '{package.Name}' are not ready. Review Package Setup before retrying.");
                return;
            }

            _packageAwaitingVerification = package;
            SetStatus($"Installing {package.DisplayName}…");
            _addRequest = Client.Add(package.Identifier);
            EnsureUpdate();
        }

        private static bool SameQueuedPackage(UnityArchitectQueuedPackage left, UnityArchitectQueuedPackage right)
        {
            return left.Source == right.Source &&
                   string.Equals(left.Name, right.Name, StringComparison.Ordinal) &&
                   string.Equals(left.Version, right.Version, StringComparison.Ordinal) &&
                   string.Equals(left.Identifier, right.Identifier, StringComparison.Ordinal);
        }

        private static bool CanInstallQueuedPackage(UnityArchitectQueuedPackage package)
        {
            foreach (UnityArchitectModulePackages module in UnityArchitectPackageCatalog.Modules)
            {
                foreach (UnityArchitectPackageRequirement requirement in module.Requirements)
                {
                    if (!UnityArchitectPackageInstallationQueue.Matches(package, requirement) ||
                        (requirement.RequiresLocalArchive && !File.Exists(requirement.LocalArchiveFullPath)))
                    {
                        continue;
                    }

                    if (module.ScopedRegistries.All(registry => UnityArchitectScopedRegistryManifest.Inspect(registry).IsReady))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static void FailQueueVerification(string message)
        {
            UnityArchitectPackageInstallationQueue.Reject();
            _hasInstalledPackageSnapshot = false;
            SetStatus(message);
            Stop();
        }

        private static void CompleteSearch()
        {
            SearchRequest request = _searchRequest;
            _searchRequest = null;

            if (request.Status != StatusCode.Success)
            {
                SearchQueue.Clear();
                SetStatus("Package update check failed: " + request.Error?.message);
                Stop();
                return;
            }

            UnityEditor.PackageManager.PackageInfo[] results = request.Result;
            for (int index = 0; index < results.Length; index++)
            {
                UnityEditor.PackageManager.PackageInfo package = results[index];
                string latest = package.versions?.latestCompatible;

                if (string.IsNullOrEmpty(latest))
                {
                    latest = package.versions?.recommended;
                }

                if (string.IsNullOrEmpty(latest))
                {
                    latest = package.version;
                }

                if (!string.IsNullOrEmpty(package.name) && !string.IsNullOrEmpty(latest))
                {
                    LatestVersions[package.name] = latest;
                }
            }

            ContinueSearch();
        }

        private static void ContinueSearch()
        {
            if (SearchQueue.Count == 0)
            {
                SetStatus("Update check complete. Latest compatible registry versions are shown beside each package.");
                Stop();
                return;
            }

            string packageName = SearchQueue.Dequeue();
            SetStatus($"Checking updates for {packageName}…");
            _searchRequest = Client.Search(packageName, false);
            EnsureUpdate();
        }

        private static bool IsQueuedPackageSatisfied(UnityArchitectQueuedPackage package)
        {
            if (!TryGetInstalledVersion(package.Name, out string installed))
            {
                return false;
            }

            return UnityArchitectPackageVersionPolicy.IsInstalledVersionSatisfied(
                package.Source,
                package.Name,
                package.Identifier,
                installed,
                package.Version);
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

        private static bool TryReadQueue(out List<UnityArchitectQueuedPackage> queue)
        {
            if (UnityArchitectPackageInstallationQueue.TryRead(out queue, out string error))
            {
                return true;
            }

            UnityArchitectPackageInstallationQueue.Reject();
            SetStatus($"Installation queue recovery failed: {error} Review requirements and choose Install again.");
            Stop();
            return false;
        }
    }
}
