using System;
using System.Collections.Generic;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    public sealed partial class OptimizationProjectConfig
    {
        private const int CurrentImportPolicyVersion = 4;
        private const int MobileDefaultsVersion = 3;

        /// <summary>Prepares a config created by the Optimizer: current policy version and New Assets Only import.</summary>
        internal void InitializeNew()
        {
            importPolicyVersion = CurrentImportPolicyVersion;
            importMode = OptimizationModels.ImportAutomationMode.NewAssetsOnly;
            EnsureDefaults();
            if (pathRules.Count == 0)
            {
                pathRules.AddRange(OptimizationDefaultProfiles.CreatePathRules());
            }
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
            if (importPolicyVersion >= MobileDefaultsVersion)
            {
                return false;
            }

            if (importPolicyVersion < 2)
            {
                AddMobileDefaults();
            }

            AddDefaultFormatRules();
            importPolicyVersion = MobileDefaultsVersion;
            return true;
        }

        /// <summary>
        /// Upgrades a version 3 config: the SFX profile is added when missing, built-in audio profiles manage their
        /// clip flags, built-in profiles set new sprites to Single, and the default audio folder rules are added
        /// when no rule names those folders. Assets already imported change only when the team applies a plan.
        /// </summary>
        private bool MigrateAudioRoles()
        {
            if (importPolicyVersion >= CurrentImportPolicyVersion)
            {
                return false;
            }

            // Not FindProfile: it runs EnsureDefaults, which runs this migration again.
            bool hasSfx = profiles.Exists(profile => profile != null && string.Equals(
                profile.Id, OptimizationDefaultProfiles.SfxId, StringComparison.OrdinalIgnoreCase));
            if (!hasSfx)
            {
                profiles.Add(OptimizationDefaultProfiles.Create().Find(profile =>
                    profile.Id == OptimizationDefaultProfiles.SfxId));
            }

            foreach (OptimizationModels.OptimizationProfile profile in profiles)
            {
                if (profile != null && OptimizationDefaultProfiles.CreateOverrides(profile.Id).Count > 0)
                {
                    profile.TryAdoptSpriteMode();
                    profile.TryAdoptClipFlags(OptimizationDefaultProfiles.ClipDefaults(profile.Id));
                }
            }

            foreach (OptimizationModels.OptimizationPathRule rule in OptimizationDefaultProfiles.CreatePathRules())
            {
                bool named = pathRules.Exists(existing => existing != null &&
                    (existing.PathPrefix ?? string.Empty).Replace('\\', '/').Trim('/').EndsWith(rule.PathPrefix,
                        StringComparison.OrdinalIgnoreCase));
                if (!named)
                {
                    pathRules.Add(rule);
                }
            }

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
        /// When the Editor loads, activates the project's only config if none is active, then upgrades and saves the
        /// active config, so import automation works without opening the Optimizer and never meets an unsaved
        /// migrated config. Several configs and no active one only log a warning: the choice stays with the team.
        /// </summary>
        [InitializeOnLoadMethod]
        private static void UpgradeActiveConfigOnLoad()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess())
            {
                return;
            }

            EditorApplication.delayCall += PrepareActiveConfig;
        }

        internal static void PrepareActiveConfig()
        {
            if (!TryGetActive(out OptimizationProjectConfig config))
            {
                List<OptimizationProjectConfig> configs = FindProjectConfigs();
                if (configs.Count > 1)
                {
                    UnityEngine.Debug.LogWarning(
                        $"Optimizer: {configs.Count} optimization configs exist and none is active. " +
                        "Select one in Tools > Unity Architect > Optimizer.");
                }

                if (configs.Count != 1)
                {
                    return;
                }

                config = configs[0];
                config.SetAsActive();
            }

            config.SaveUpgrade();
        }

        /// <summary>Upgrades the config and writes it to disk when an upgrade ran since the last save.</summary>
        internal void SaveUpgrade()
        {
            EnsureDefaults();
            if (_hasUnsavedUpgrade && EditorUtility.IsPersistent(this))
            {
                EditorUtility.SetDirty(this);
            }

            AssetDatabase.SaveAssetIfDirty(this);
            _hasUnsavedUpgrade = false;
        }

        internal static List<OptimizationProjectConfig> FindProjectConfigs()
        {
            var configs = new List<OptimizationProjectConfig>();
            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(OptimizationProjectConfig)))
            {
                var config = AssetDatabase.LoadAssetAtPath<OptimizationProjectConfig>(AssetDatabase.GUIDToAssetPath(guid));
                if (config != null)
                {
                    configs.Add(config);
                }
            }

            return configs;
        }
    }
}
