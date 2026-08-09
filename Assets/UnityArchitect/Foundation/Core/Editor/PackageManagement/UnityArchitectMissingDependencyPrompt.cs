using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.PackageManager;

namespace UnityArchitect.Editor.PackageManagement
{
    [InitializeOnLoad]
    internal static class UnityArchitectMissingDependencyPrompt
    {
        private const string PromptFingerprintKey =
            "UnityArchitect.PackageSetup.MissingPromptFingerprint";
        private const string ReadyStatus =
            "Package requirements are ready.";

        private static bool _scheduled;

        static UnityArchitectMissingDependencyPrompt()
        {
            UnityArchitectPackageInstaller.Changed += Schedule;
            Events.registeredPackages += _ => Schedule();
            Schedule();
        }

        private static void Schedule()
        {
            if (_scheduled)
            {
                return;
            }

            _scheduled = true;
            EditorApplication.delayCall += Evaluate;
        }

        private static void Evaluate()
        {
            _scheduled = false;

            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling ||
                EditorApplication.isUpdating ||
                UnityArchitectPackageInstaller.IsBusy ||
                !string.Equals(
                    UnityArchitectPackageInstaller.Status,
                    ReadyStatus,
                    StringComparison.Ordinal))
            {
                return;
            }

            UnityArchitectPackageCatalog.Refresh();
            if (UnityArchitectPackageCatalog.Issues.Count > 0)
            {
                return;
            }

            var missingModules = new List<UnityArchitectModulePackages>();
            var fingerprintParts = new List<string>();
            IReadOnlyList<UnityArchitectModulePackages> modules =
                UnityArchitectPackageCatalog.Modules;

            for (int moduleIndex = 0;
                 moduleIndex < modules.Count;
                 moduleIndex++)
            {
                UnityArchitectModulePackages module = modules[moduleIndex];
                if (!module.IsInstalledPackageManifest)
                {
                    continue;
                }

                bool missing = false;
                for (int requirementIndex = 0;
                     requirementIndex < module.Requirements.Length;
                     requirementIndex++)
                {
                    UnityArchitectPackageRequirement requirement =
                        module.Requirements[requirementIndex];
                    if (!UnityArchitectPackageInstaller.IsSatisfied(
                            requirement))
                    {
                        missing = true;
                        fingerprintParts.Add(
                            module.Id + ":" + requirement.PackageName +
                            "@" + requirement.Version);
                    }
                }

                if (missing)
                {
                    missingModules.Add(module);
                }
            }

            if (missingModules.Count == 0)
            {
                SessionState.EraseString(PromptFingerprintKey);
                return;
            }

            fingerprintParts.Sort(StringComparer.Ordinal);
            string fingerprint = string.Join("|", fingerprintParts);
            if (string.Equals(
                    SessionState.GetString(
                        PromptFingerprintKey,
                        string.Empty),
                    fingerprint,
                    StringComparison.Ordinal))
            {
                return;
            }

            SessionState.SetString(PromptFingerprintKey, fingerprint);
            string moduleNames = string.Join(
                ", ",
                missingModules.ConvertAll(module => module.Name));
            bool openSetup = EditorUtility.DisplayDialog(
                "Unity Architect dependencies required",
                "Imported Unity Architect modules require external " +
                "packages before their assemblies can compile:\n\n" +
                moduleNames +
                "\n\nOpen Package Setup to review and install them?",
                "Open Package Setup",
                "Later");

            if (openSetup)
            {
                UnityArchitectPackageSetupWindow.Open(
                    missingModules[0].Id);
            }
        }
    }
}
