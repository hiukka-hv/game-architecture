using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;

namespace UnityArchitect.Editor.PackageManagement
{
    /// <summary>
    /// Prompts once per editor session when installed Unity Architect modules have unmet package or registry requirements.
    /// </summary>
    [InitializeOnLoad]
    internal static class UnityArchitectMissingDependencyPrompt
    {
        private const string PromptFingerprintKey = "UnityArchitect.PackageSetup.MissingPromptFingerprint";
        private const string InstalledModulesFingerprintKey = "UnityArchitect.PackageSetup.InstalledModulesFingerprint";
        private const double RefreshTimeoutSeconds = 60d;
        private const double RefreshRetrySeconds = 1d;

        private static bool _pendingEvaluation;
        private static int _requiredSnapshotVersion;
        private static string _lastRefreshFailure;
        private static double _deadline;
        private static double _nextRefreshAttempt;

        static UnityArchitectMissingDependencyPrompt()
        {
            UnityArchitectPackageInstaller.Changed += HandleInstallerChanged;
            Events.registeredPackages += _ => BeginEvaluation();
            BeginEvaluation();
        }

        private static void BeginEvaluation()
        {
            _pendingEvaluation = true;
            _requiredSnapshotVersion = UnityArchitectPackageInstaller.InstalledPackageSnapshotVersion + 1;
            _lastRefreshFailure = null;
            _deadline = EditorApplication.timeSinceStartup +
                        RefreshTimeoutSeconds;
            _nextRefreshAttempt = EditorApplication.timeSinceStartup;
            EditorApplication.update -= Evaluate;
            EditorApplication.update += Evaluate;
        }

        private static void HandleInstallerChanged()
        {
            if (_pendingEvaluation)
            {
                EditorApplication.update -= Evaluate;
                EditorApplication.update += Evaluate;
            }
        }

        private static void Evaluate()
        {
            if (!_pendingEvaluation)
            {
                StopEvaluation();
                return;
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling ||
                EditorApplication.isUpdating ||
                UnityArchitectPackageInstaller.IsBusy)
            {
                _deadline = EditorApplication.timeSinceStartup + RefreshTimeoutSeconds;
                return;
            }

            if (!UnityArchitectPackageInstaller
                    .HasInstalledPackageSnapshot ||
                UnityArchitectPackageInstaller.InstalledPackageSnapshotVersion <
                _requiredSnapshotVersion)
            {
                TryRefreshInstalledSnapshot();
                return;
            }

            UnityArchitectPackageCatalog.Refresh();
            if (UnityArchitectPackageCatalog.Issues.Count > 0)
            {
                Debug.LogWarning(
                    "Unity Architect package requirements have manifest issues. " +
                    "Open Tools > Unity Architect > Package Setup to review them.");
                StopEvaluation();
                return;
            }

            var missingModules = new List<UnityArchitectModulePackages>();
            var fingerprintParts = new List<string>();
            var installedModuleParts = new List<string>();
            CollectMissingModules(UnityArchitectPackageCatalog.Modules, missingModules, fingerprintParts, installedModuleParts);
            UpdateInstalledModulesFingerprint(installedModuleParts);

            if (missingModules.Count == 0)
            {
                SessionState.EraseString(PromptFingerprintKey);
                StopEvaluation();
                return;
            }

            fingerprintParts.Sort(StringComparer.Ordinal);
            string fingerprint = Hash128.Compute(string.Join("|", fingerprintParts)).ToString();
            if (string.Equals(SessionState.GetString(PromptFingerprintKey, string.Empty), fingerprint, StringComparison.Ordinal))
            {
                StopEvaluation();
                return;
            }

            SessionState.SetString(PromptFingerprintKey, fingerprint);
            PromptForMissingModules(missingModules);
            StopEvaluation();
        }

        private static void TryRefreshInstalledSnapshot()
        {
            if (CheckTimeout())
            {
                return;
            }

            if (EditorApplication.timeSinceStartup < _nextRefreshAttempt)
            {
                return;
            }

            _nextRefreshAttempt = EditorApplication.timeSinceStartup +
                RefreshRetrySeconds;
            if (!UnityArchitectPackageInstaller.TryRefreshFromRegisteredPackages(out string failure))
            {
                _lastRefreshFailure = failure;
            }
        }

        private static void CollectMissingModules(IReadOnlyList<UnityArchitectModulePackages> modules,
            List<UnityArchitectModulePackages> missingModules, List<string> fingerprintParts, List<string> installedModuleParts)
        {
            for (int moduleIndex = 0; moduleIndex < modules.Count; moduleIndex++)
            {
                UnityArchitectModulePackages module = modules[moduleIndex];
                if (!module.IsInstalledPackageManifest)
                {
                    continue;
                }

                installedModuleParts.Add(module.Id);
                if (CollectMissingRequirements(module, fingerprintParts))
                {
                    missingModules.Add(module);
                }
            }
        }

        private static bool CollectMissingRequirements(UnityArchitectModulePackages module, List<string> fingerprintParts)
        {
            bool missing = false;
            for (int requirementIndex = 0; requirementIndex < module.Requirements.Length; requirementIndex++)
            {
                UnityArchitectPackageRequirement requirement = module.Requirements[requirementIndex];
                if (!UnityArchitectPackageInstaller.IsSatisfied(requirement))
                {
                    missing = true;
                    fingerprintParts.Add(BuildFingerprintPart(module.Id, requirement.PackageName, requirement.Version,
                        requirement.Source.ToString(), requirement.InstallIdentifier));
                }
            }

            foreach (UnityArchitectScopedRegistryRequirement registry in module.ScopedRegistries)
            {
                UnityArchitectScopedRegistryStatus status = UnityArchitectScopedRegistryManifest.Inspect(registry);
                if (!status.IsReady)
                {
                    missing = true;
                    fingerprintParts.Add(BuildFingerprintPart(module.Id, registry.Name, registry.Url, status.State.ToString(),
                        string.Join(",", registry.Scopes)));
                }
            }

            return missing;
        }

        private static void UpdateInstalledModulesFingerprint(List<string> installedModuleParts)
        {
            installedModuleParts.Sort(StringComparer.Ordinal);
            string installedModulesFingerprint = string.Join("|", installedModuleParts);
            string previousInstalledModulesFingerprint = SessionState.GetString(InstalledModulesFingerprintKey, string.Empty);
            if (!string.Equals(previousInstalledModulesFingerprint, installedModulesFingerprint, StringComparison.Ordinal))
            {
                SessionState.SetString(InstalledModulesFingerprintKey, installedModulesFingerprint);
                SessionState.EraseString(PromptFingerprintKey);
            }
        }

        private static void PromptForMissingModules(List<UnityArchitectModulePackages> missingModules)
        {
            string moduleNames = string.Join(", ", missingModules.ConvertAll(module => module.Name));
            string message =
                "Imported Unity Architect modules have external package or scoped registry requirements that are not ready:\n\n" +
                moduleNames +
                "\n\nOpen Package Setup to review and install them?";

            if (Application.isBatchMode)
            {
                Debug.LogWarning(
                    "Unity Architect external package or registry requirements are not ready: " +
                    moduleNames + ". Open Tools > Unity Architect > " +
                    "Package Setup in an interactive Editor session.");
                return;
            }

            bool openSetup = EditorUtility.DisplayDialog("Unity Architect dependencies required", message, "Open Package Setup", "Later");

            if (openSetup)
            {
                UnityArchitectPackageSetupWindow.Open(missingModules[0].Id);
            }
        }

        private static string BuildFingerprintPart(params string[] fields)
        {
            var builder = new System.Text.StringBuilder();
            foreach (string field in fields)
            {
                string value = field ?? string.Empty;
                builder.Append(value.Length).Append(':').Append(value);
            }

            return Hash128.Compute(builder.ToString()).ToString();
        }

        private static bool CheckTimeout()
        {
            if (EditorApplication.timeSinceStartup < _deadline)
            {
                return false;
            }

            Debug.LogWarning(
                "Unity Architect could not refresh installed package " +
                $"state within {RefreshTimeoutSeconds} seconds. Open Tools > Unity Architect > " +
                "Package Setup to retry." +
                (string.IsNullOrWhiteSpace(_lastRefreshFailure)
                    ? string.Empty
                    : " Last error: " + _lastRefreshFailure));
            StopEvaluation();
            return true;
        }

        private static void StopEvaluation()
        {
            _pendingEvaluation = false;
            EditorApplication.update -= Evaluate;
        }
    }
}
