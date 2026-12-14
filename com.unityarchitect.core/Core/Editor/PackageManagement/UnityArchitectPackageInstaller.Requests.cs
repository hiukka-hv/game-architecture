using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;

namespace UnityArchitect.Editor.PackageManagement
{
    internal static partial class UnityArchitectPackageInstaller
    {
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
