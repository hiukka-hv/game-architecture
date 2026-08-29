using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace UnityArchitect.Editor.PackageManagement
{
    [InitializeOnLoad]
    internal static class UnityArchitectPackageInstaller
    {
        private const string QueueKey =
            "UnityArchitect.PackageSetup.Queue";
        private const string StatusKey =
            "UnityArchitect.PackageSetup.Status";

        private static readonly Dictionary<string, string>
            InstalledVersions = new Dictionary<string, string>(
                StringComparer.Ordinal);
        private static readonly Dictionary<string, string>
            LatestVersions = new Dictionary<string, string>(
                StringComparer.Ordinal);
        private static readonly Queue<string> SearchQueue =
            new Queue<string>();

        private static ListRequest _listRequest;
        private static AddRequest _addRequest;
        private static SearchRequest _searchRequest;
        private static bool _waitingForRegistryResolve;
        private static int _registryStableFrames;
        private static bool _hasInstalledPackageSnapshot;
        private static int _installedPackageSnapshotVersion;

        public static event Action Changed;

        public static bool IsBusy =>
            _listRequest != null ||
            _addRequest != null ||
            _searchRequest != null ||
            _waitingForRegistryResolve ||
            ReadQueue().Count > 0;

        public static bool HasInstalledPackageSnapshot =>
            _hasInstalledPackageSnapshot;

        public static int InstalledPackageSnapshotVersion =>
            _installedPackageSnapshotVersion;

        public static string Status =>
            SessionState.GetString(
                StatusKey,
                "Inspect package requirements, then install only the " +
                "modules this project uses.");

        public static bool TryGetInstalledVersion(
            string packageName,
            out string version)
        {
            return InstalledVersions.TryGetValue(packageName, out version);
        }

        public static bool TryGetLatestVersion(
            string packageName,
            out string version)
        {
            return LatestVersions.TryGetValue(packageName, out version);
        }

        public static void Refresh()
        {
            if (_listRequest != null ||
                _addRequest != null ||
                _searchRequest != null ||
                _waitingForRegistryResolve)
            {
                return;
            }

            _hasInstalledPackageSnapshot = false;
            SetStatus("Refreshing installed packages…");
            _listRequest = Client.List(true, true);
            EnsureUpdate();
        }

        internal static bool TryRefreshFromRegisteredPackages(
            out string failure)
        {
            try
            {
                UnityEditor.PackageManager.PackageInfo[] packages =
                    UnityEditor.PackageManager.PackageInfo
                        .GetAllRegisteredPackages();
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

        public static void Install(
            UnityArchitectModulePackages module)
        {
            if (module == null)
            {
                throw new ArgumentNullException(nameof(module));
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
            {
                SetStatus(
                    "Package installation is unavailable while Unity is " +
                    "playing, compiling, or updating.");
                return;
            }

            var registriesToConfigure =
                new List<UnityArchitectScopedRegistryRequirement>();
            for (int index = 0;
                 index < module.ScopedRegistries.Length;
                 index++)
            {
                UnityArchitectScopedRegistryRequirement registry =
                    module.ScopedRegistries[index];
                UnityArchitectScopedRegistryStatus status =
                    UnityArchitectScopedRegistryManifest.Inspect(registry);
                if (status.IsReady)
                {
                    continue;
                }

                if (!status.CanRepair)
                {
                    SetStatus(status.Message);
                    return;
                }

                registriesToConfigure.Add(registry);
            }

            if (registriesToConfigure.Count > 0)
            {
                if (Application.isBatchMode)
                {
                    SetStatus(
                        "Scoped registry changes require explicit review " +
                        "and cannot be confirmed in batch mode.");
                    return;
                }

                bool confirmed = EditorUtility.DisplayDialog(
                    "Configure Scoped Registries",
                    UnityArchitectScopedRegistryManifest.BuildConfirmation(
                        registriesToConfigure),
                    "Configure and Continue",
                    "Cancel");
                if (!confirmed)
                {
                    SetStatus("Scoped registry setup was cancelled.");
                    return;
                }
            }

            if (UnityArchitectPackageCatalog.Issues.Count > 0)
            {
                SetStatus(
                    "Resolve package requirements manifest issues before " +
                    "installing packages.");
                return;
            }

            List<QueuedPackage> queue = ReadQueue();
            var queuedNames = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < queue.Count; index++)
            {
                queuedNames.Add(queue[index].Name);
            }

            for (int index = 0;
                 index < module.Requirements.Length;
                 index++)
            {
                UnityArchitectPackageRequirement requirement =
                    module.Requirements[index];

                if (UnityArchitectPackageCatalog.HasConflict(requirement))
                {
                    SetStatus(
                        $"Resolve the version conflict for " +
                        $"'{requirement.PackageName}' before installing.");
                    return;
                }

                if (IsSatisfied(requirement) ||
                    queuedNames.Contains(requirement.PackageName))
                {
                    continue;
                }

                if (requirement.RequiresLocalArchive &&
                    !File.Exists(requirement.LocalArchiveFullPath))
                {
                    SetStatus(
                        $"Cannot install {requirement.DisplayName}: local " +
                        $"archive '{requirement.LocalArchivePath}' is " +
                        "missing.");
                    return;
                }

                queue.Add(new QueuedPackage(
                    requirement.PackageName,
                    requirement.DisplayName,
                    requirement.Version,
                    requirement.InstallIdentifier));
                queuedNames.Add(requirement.PackageName);
            }

            if (!UnityArchitectScopedRegistryManifest.TryEnsure(
                    registriesToConfigure,
                    out bool registryChanged,
                    out string registryError))
            {
                SetStatus(
                    "Scoped registry configuration failed: " +
                    registryError);
                return;
            }

            if (queue.Count == 0 && !registryChanged)
            {
                SetStatus($"{module.Name} requirements are already ready.");
                return;
            }

            WriteQueue(queue);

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

        public static void CheckForUpdates(
            IReadOnlyList<UnityArchitectModulePackages> modules)
        {
            if (modules == null)
            {
                throw new ArgumentNullException(nameof(modules));
            }

            if (IsBusy)
            {
                return;
            }

            LatestVersions.Clear();
            SearchQueue.Clear();
            var packageNames = new SortedSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < modules.Count; index++)
            {
                UnityArchitectPackageRequirement[] requirements =
                    modules[index].Requirements;
                for (int packageIndex = 0;
                     packageIndex < requirements.Length;
                     packageIndex++)
                {
                    UnityArchitectPackageRequirement requirement =
                        requirements[packageIndex];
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
                SetStatus(
                    "No registry packages support an online update check.");
                return;
            }

            SetStatus("Checking compatible package updates…");
            ContinueSearch();
        }

        public static bool IsSatisfied(
            UnityArchitectPackageRequirement requirement)
        {
            if (!TryGetInstalledVersion(
                    requirement.PackageName,
                    out string installed))
            {
                return false;
            }

            return UnityArchitectPackageCatalog
                .IsInstalledVersionSatisfied(requirement, installed);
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
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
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
                ClearQueue();
                SetStatus(
                    "Could not inspect installed packages: " +
                    request.Error?.message);
                Stop();
                return;
            }

            ApplyInstalledPackageSnapshot(request.Result);
            Changed?.Invoke();
            ContinueQueue();
        }

        private static void ApplyInstalledPackageSnapshot(
            IEnumerable<UnityEditor.PackageManager.PackageInfo> packages)
        {
            InstalledVersions.Clear();
            foreach (UnityEditor.PackageManager.PackageInfo package
                     in packages)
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
                ClearQueue();
                SetStatus(
                    "Package installation failed: " +
                    request.Error?.message);
                Stop();
                return;
            }

            List<QueuedPackage> queue = ReadQueue();
            if (queue.Count > 0)
            {
                queue.RemoveAt(0);
                WriteQueue(queue);
            }

            Client.Resolve();
            SetStatus($"Installed {request.Result.displayName}.");
            _hasInstalledPackageSnapshot = false;
            _listRequest = Client.List(true, true);
            EnsureUpdate();
        }

        private static void ContinueQueue()
        {
            List<QueuedPackage> queue = ReadQueue();

            while (queue.Count > 0 &&
                   IsQueuedPackageSatisfied(queue[0]))
            {
                queue.RemoveAt(0);
                WriteQueue(queue);
            }

            if (queue.Count == 0)
            {
                SetStatus("Package requirements are ready.");
                Stop();
                return;
            }

            QueuedPackage package = queue[0];
            SetStatus($"Installing {package.DisplayName}…");
            _addRequest = Client.Add(package.Identifier);
            EnsureUpdate();
        }

        private static void CompleteSearch()
        {
            SearchRequest request = _searchRequest;
            _searchRequest = null;

            if (request.Status != StatusCode.Success)
            {
                SearchQueue.Clear();
                SetStatus(
                    "Package update check failed: " +
                    request.Error?.message);
                Stop();
                return;
            }

            UnityEditor.PackageManager.PackageInfo[] results =
                request.Result;
            for (int index = 0; index < results.Length; index++)
            {
                UnityEditor.PackageManager.PackageInfo package =
                    results[index];
                string latest = package.versions?.latestCompatible;

                if (string.IsNullOrEmpty(latest))
                {
                    latest = package.versions?.recommended;
                }

                if (string.IsNullOrEmpty(latest))
                {
                    latest = package.version;
                }

                if (!string.IsNullOrEmpty(package.name) &&
                    !string.IsNullOrEmpty(latest))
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
                SetStatus(
                    "Update check complete. Latest compatible registry " +
                    "versions are shown beside each package.");
                Stop();
                return;
            }

            string packageName = SearchQueue.Dequeue();
            SetStatus($"Checking updates for {packageName}…");
            _searchRequest = Client.Search(packageName, false);
            EnsureUpdate();
        }

        private static bool IsQueuedPackageSatisfied(
            QueuedPackage package)
        {
            if (!TryGetInstalledVersion(package.Name, out string installed))
            {
                return false;
            }

            return UnityArchitectPackageCatalog
                .IsInstalledVersionSatisfied(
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
            Changed?.Invoke();
        }

        private static void SetStatus(string status)
        {
            SessionState.SetString(StatusKey, status ?? string.Empty);
            Changed?.Invoke();
        }

        private static List<QueuedPackage> ReadQueue()
        {
            string serialized = SessionState.GetString(QueueKey, string.Empty);
            var queue = new List<QueuedPackage>();

            if (string.IsNullOrEmpty(serialized))
            {
                return queue;
            }

            string[] lines = serialized.Split(
                new[] { '\n' },
                StringSplitOptions.RemoveEmptyEntries);

            for (int index = 0; index < lines.Length; index++)
            {
                string[] fields = lines[index].Split('\t');
                if (fields.Length == 4)
                {
                    queue.Add(new QueuedPackage(
                        fields[0],
                        fields[1],
                        fields[2],
                        fields[3]));
                }
            }

            return queue;
        }

        private static void WriteQueue(List<QueuedPackage> queue)
        {
            if (queue == null || queue.Count == 0)
            {
                ClearQueue();
                return;
            }

            var lines = new string[queue.Count];
            for (int index = 0; index < queue.Count; index++)
            {
                QueuedPackage package = queue[index];
                lines[index] = string.Join(
                    "\t",
                    package.Name,
                    package.DisplayName,
                    package.Version,
                    package.Identifier);
            }

            SessionState.SetString(QueueKey, string.Join("\n", lines));
        }

        private static void ClearQueue()
        {
            SessionState.EraseString(QueueKey);
        }

        private readonly struct QueuedPackage
        {
            public string Name { get; }
            public string DisplayName { get; }
            public string Version { get; }
            public string Identifier { get; }

            public QueuedPackage(
                string name,
                string displayName,
                string version,
                string identifier)
            {
                Name = name;
                DisplayName = displayName;
                Version = version;
                Identifier = identifier;
            }
        }
    }
}
