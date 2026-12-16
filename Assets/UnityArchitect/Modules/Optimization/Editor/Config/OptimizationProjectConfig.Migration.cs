using System;
using System.Collections.Generic;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    public sealed partial class OptimizationProjectConfig
    {
        private const int CurrentImportPolicyVersion = 3;

        /// <summary>Prepares a config created by the Optimizer: current policy version and New Assets Only import.</summary>
        internal void InitializeNew()
        {
            importPolicyVersion = CurrentImportPolicyVersion;
            importMode = OptimizationModels.ImportAutomationMode.NewAssetsOnly;
            EnsureDefaults();
        }

        /// <summary>Converts the version 0 boolean automation flag to an import mode.</summary>
        private bool MigrateLegacyImportMode()
        {
            if (importPolicyVersion != 0)
            {
                return false;
            }

            importMode = importAutomationEnabled
                ? OptimizationModels.ImportAutomationMode.EnforcePolicy
                : OptimizationModels.ImportAutomationMode.Disabled;
            importAutomationEnabled = false;
            importPolicyVersion = 1;
            return true;
        }

        private bool MigrateMobileDefaults()
        {
            if (importPolicyVersion >= CurrentImportPolicyVersion)
            {
                return false;
            }

            if (importPolicyVersion < 2)
            {
                AddMobileDefaults();
            }

            AddDefaultFormatRules();
            importPolicyVersion = CurrentImportPolicyVersion;
            return true;
        }

        /// <summary>
        /// Upgrades a version 2 config: rows of built-in profiles without format rules get the default rules, so
        /// small textures, normal maps and alpha textures stop using the row's single block size.
        /// </summary>
        private void AddDefaultFormatRules()
        {
            foreach (OptimizationModels.OptimizationProfile profile in profiles)
            {
                if (profile == null)
                {
                    continue;
                }

                foreach (OptimizationModels.TexturePlatformOverride entry in profile.TextureOverrides)
                {
                    entry?.TryAddDefaultRules(OptimizationDefaultProfiles.CreateRules(profile.Id, entry.PlatformName));
                }
            }
        }

        /// <summary>
        /// Upgrades a version 1 config: built-in profiles gain their default texture overrides when they
        /// have none, and the Music Streaming profile is added when missing. Custom profiles stay unchanged.
        /// </summary>
        private void AddMobileDefaults()
        {
            foreach (OptimizationModels.OptimizationProfile profile in profiles)
            {
                if (profile != null)
                {
                    IReadOnlyList<OptimizationModels.TexturePlatformOverride> defaults =
                        OptimizationDefaultProfiles.CreateOverrides(profile.Id);
                    if (defaults.Count > 0)
                    {
                        profile.TryAddDefaultOverrides(defaults);
                    }
                }
            }

            bool hasMusic = profiles.Exists(profile => profile != null && string.Equals(
                profile.Id, OptimizationDefaultProfiles.MusicStreamingId, StringComparison.OrdinalIgnoreCase));
            if (!hasMusic)
            {
                profiles.Add(OptimizationDefaultProfiles.Create().Find(profile =>
                    profile.Id == OptimizationDefaultProfiles.MusicStreamingId));
            }
        }

        /// <summary>
        /// Upgrades and saves the active config once the Editor loads, so import automation never sees
        /// an unsaved migrated config and skips assets.
        /// </summary>
        [InitializeOnLoadMethod]
        private static void UpgradeActiveConfigOnLoad()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess())
            {
                return;
            }

            EditorApplication.delayCall += () =>
            {
                if (TryGetActive(out OptimizationProjectConfig config) &&
                    config.importPolicyVersion < CurrentImportPolicyVersion)
                {
                    config.EnsureDefaults();
                    AssetDatabase.SaveAssetIfDirty(config);
                }
            };
        }
    }
}
