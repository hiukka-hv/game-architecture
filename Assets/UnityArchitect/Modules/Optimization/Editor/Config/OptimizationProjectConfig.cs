using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    [CreateAssetMenu(
        fileName = "OptimizationProjectConfig",
        menuName = "Unity Architect/Optimization/Project Config")]
    /// <summary>Project-wide optimization configuration: profiles, budgets and import automation.</summary>
    public sealed partial class OptimizationProjectConfig : ScriptableObject
    {
        internal const string ActiveConfigObjectName =
            "com.unityarchitect.optimization.active-config";
        internal const string ActiveConfigDependencyName =
            "UnityArchitect.Optimization.ActiveConfig";

        [SerializeField]
        [HideInInspector]
        private bool importAutomationEnabled;

        [SerializeField, HideInInspector]
        private int importPolicyVersion;

        [SerializeField]
        [Tooltip("New Assets Only preserves assets with existing meta files. Enforce Policy reapplies managed fields.")]
        private OptimizationModels.ImportAutomationMode importMode;


        [SerializeField]
        private string defaultProfileId =
            OptimizationDefaultProfiles.BalancedId;

        [SerializeField]
        private List<OptimizationModels.OptimizationProfile> profiles =
            new List<OptimizationModels.OptimizationProfile>();

        [SerializeField]
        private List<OptimizationModels.OptimizationPathRule> pathRules =
            new List<OptimizationModels.OptimizationPathRule>();

        [SerializeField]
        private List<OptimizationModels.OptimizationSizeBudget> sizeBudgets =
            new List<OptimizationModels.OptimizationSizeBudget>();

        public OptimizationModels.ImportAutomationMode ImportMode => importMode;
        public bool ApplyRulesOnImport => importMode != OptimizationModels.ImportAutomationMode.Disabled;

        internal bool ShouldApplyImport(bool importSettingsMissing)
        {
            return importMode == OptimizationModels.ImportAutomationMode.EnforcePolicy ||
                   (importMode == OptimizationModels.ImportAutomationMode.NewAssetsOnly && importSettingsMissing);
        }
        public string DefaultProfileId => defaultProfileId;
        public IReadOnlyList<OptimizationModels.OptimizationProfile>
            Profiles => profiles;
        public IReadOnlyList<OptimizationModels.OptimizationPathRule>
            PathRules => pathRules;

        internal bool TryValidate(out string error)
        {
            EnsureDefaults();
            error = string.Empty;
            if (!Enum.IsDefined(typeof(OptimizationModels.ImportAutomationMode), importMode))
            {
                error = "Unsupported import automation mode.";
                return false;
            }

            return TryValidateProfiles(out HashSet<string> profileIds, out error) &&
                TryValidatePathRules(profileIds, out error) &&
                TryValidateSizeBudgets(out error);
        }

        private bool TryValidateProfiles(out HashSet<string> profileIds, out string error)
        {
            error = string.Empty;
            profileIds = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);

            for (int index = 0; index < profiles.Count; index++)
            {
                OptimizationModels.OptimizationProfile profile =
                    profiles[index];
                string profileError = "Profile is missing.";
                if (profile == null || !profile.TryValidate(out profileError))
                {
                    error = $"Optimization profile at index {index} is " +
                            "invalid: " +
                            (profile == null
                                ? "Profile is missing."
                                : profileError);
                    return false;
                }

                if (!profileIds.Add(profile.Id))
                {
                    error = $"Optimization profile ID '{profile.Id}' is " +
                            "duplicated.";
                    return false;
                }
            }

            if (!profileIds.Contains(defaultProfileId ?? string.Empty))
            {
                error = "The default optimization profile does not exist.";
                return false;
            }

            return true;
        }

        private bool TryValidatePathRules(HashSet<string> profileIds, out string error)
        {
            error = string.Empty;
            for (int index = 0; index < pathRules.Count; index++)
            {
                OptimizationModels.OptimizationPathRule rule =
                    pathRules[index];
                if (rule == null)
                {
                    error = $"Optimization path rule at index {index} is " +
                            "missing.";
                    return false;
                }

                if (!Enum.IsDefined(
                        typeof(OptimizationModels.AssetKind),
                        rule.AssetKind))
                {
                    error = $"Optimization path rule at index {index} has " +
                            "an unsupported asset kind.";
                    return false;
                }

                if (!TryValidatePathPrefix(rule.PathPrefix, rule.MatchAnywhere, out string pathError))
                {
                    error = $"Optimization path rule at index {index} is " +
                            "invalid: " + pathError;
                    return false;
                }

                if (!rule.IsExcluded &&
                    !profileIds.Contains(rule.ProfileId ?? string.Empty))
                {
                    error = $"Optimization path rule at index {index} " +
                            "references a profile that does not exist.";
                    return false;
                }
            }

            return true;
        }

        private bool TryValidateSizeBudgets(out string error)
        {
            error = string.Empty;
            var budgetIds = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            for (int index = 0; index < sizeBudgets.Count; index++)
            {
                OptimizationModels.OptimizationSizeBudget budget =
                    sizeBudgets[index];
                string budgetError = "Budget is missing.";
                if (budget == null ||
                    !budget.TryValidate(out budgetError))
                {
                    error = $"Optimization size budget at index {index} is " +
                            "invalid: " +
                            (budget == null
                                ? "Budget is missing."
                                : budgetError);
                    return false;
                }

                if (!budgetIds.Add(budget.PlatformId))
                {
                    error = $"Optimization size budget platform ID " +
                            $"'{budget.PlatformId}' is duplicated.";
                    return false;
                }
            }

            return true;
        }

        // An upgrade can run during an import, where the dirty flag does not last; PrepareActiveConfig saves it later.
        [NonSerialized]
        private bool _hasUnsavedUpgrade;

        internal void EnsureDefaults()
        {
            bool changed = MigrateLegacyImportMode();
            if (profiles == null)
            {
                profiles = new List<OptimizationModels.OptimizationProfile>();
                changed = true;
            }

            if (profiles.Count == 0)
            {
                profiles.AddRange(OptimizationDefaultProfiles.Create());
                changed = true;
            }

            changed |= MigrateMobileDefaults();
            if (pathRules == null)
            {
                pathRules = new List<OptimizationModels.OptimizationPathRule>();
                changed = true;
            }

            changed |= MigrateAudioRoles();

            if (sizeBudgets == null)
            {
                sizeBudgets =
                    new List<OptimizationModels.OptimizationSizeBudget>();
                changed = true;
            }

            if (string.IsNullOrWhiteSpace(defaultProfileId))
            {
                defaultProfileId = OptimizationDefaultProfiles.BalancedId;
                changed = true;
            }

            if (changed && EditorUtility.IsPersistent(this) &&
                !AssetDatabase.IsAssetImportWorkerProcess())
            {
                EditorUtility.SetDirty(this);
            }

            _hasUnsavedUpgrade |= changed;
        }

        internal OptimizationModels.OptimizationProfile FindProfile(
            string profileId)
        {
            EnsureDefaults();
            for (int index = 0; index < profiles.Count; index++)
            {
                OptimizationModels.OptimizationProfile profile =
                    profiles[index];
                if (profile != null && string.Equals(
                        profile.Id,
                        profileId,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return profile;
                }
            }

            return null;
        }

        internal bool TryResolveSizeBudget(
            OptimizationModels.PlatformDescriptor platform,
            out OptimizationSizeSnapshot.Budget budget)
        {
            EnsureDefaults();
            string targetId = platform?.Id ?? string.Empty;
            OptimizationModels.OptimizationSizeBudget wildcard = null;

            for (int index = 0; index < sizeBudgets.Count; index++)
            {
                OptimizationModels.OptimizationSizeBudget candidate =
                    sizeBudgets[index];
                if (candidate == null)
                {
                    continue;
                }

                if (string.Equals(
                        candidate.PlatformId,
                        targetId,
                        StringComparison.OrdinalIgnoreCase))
                {
                    budget = candidate.ToRuntimeBudget(targetId, true);
                    return true;
                }

                if (string.Equals(
                        candidate.PlatformId,
                        "*",
                        StringComparison.Ordinal))
                {
                    wildcard = candidate;
                }
            }

            if (wildcard != null)
            {
                budget = wildcard.ToRuntimeBudget(targetId, false);
                return true;
            }

            budget = OptimizationSizeSnapshot.Budget.Unconfigured(targetId);
            return false;
        }

        internal bool HasExactSizeBudget(string platformId)
        {
            EnsureDefaults();
            for (int index = 0; index < sizeBudgets.Count; index++)
            {
                OptimizationModels.OptimizationSizeBudget budget =
                    sizeBudgets[index];
                if (budget != null && string.Equals(
                        budget.PlatformId,
                        platformId,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        internal bool EnsureSizeBudget(string platformId)
        {
            EnsureDefaults();
            if (HasExactSizeBudget(platformId))
            {
                return false;
            }

            OptimizationModels.OptimizationSizeBudget budget =
                OptimizationModels.OptimizationSizeBudget.Create(platformId);
            if (!budget.TryValidate(out _))
            {
                return false;
            }

            sizeBudgets.Add(budget);
            return true;
        }

        internal void SetAsActive()
        {
            string path = AssetDatabase.GetAssetPath(this);
            if (string.IsNullOrEmpty(path) ||
                !EditorUtility.IsPersistent(this))
            {
                throw new InvalidOperationException(
                    "The active optimization config must be a saved " +
                    "project asset.");
            }

            if (TryGetActive(out OptimizationProjectConfig activeConfig) &&
                activeConfig == this)
            {
                RegisterActiveDependency();
                return;
            }

            EditorBuildSettings.AddConfigObject(
                ActiveConfigObjectName,
                this,
                true);
            RegisterActiveDependency();
        }

        internal static bool TryGetActive(
            out OptimizationProjectConfig config)
        {
            return EditorBuildSettings.TryGetConfigObject<
                       OptimizationProjectConfig>(
                ActiveConfigObjectName,
                out config) &&
                   config != null;
        }

        internal static void ClearActive()
        {
            EditorBuildSettings.RemoveConfigObject(ActiveConfigObjectName);
            RegisterActiveDependency();
        }

        internal bool TryGetIdentity(
            out string guid,
            out string fingerprint)
        {
            EnsureDefaults();
            if (EditorUtility.IsDirty(this))
            {
                guid = string.Empty;
                fingerprint = string.Empty;
                return false;
            }

            string path = AssetDatabase.GetAssetPath(this);
            guid = string.IsNullOrEmpty(path)
                ? string.Empty
                : AssetDatabase.AssetPathToGUID(path);
            fingerprint = string.IsNullOrEmpty(guid)
                ? string.Empty
                : CalculateFingerprint();
            return !string.IsNullOrEmpty(guid) &&
                   !string.IsNullOrEmpty(fingerprint);
        }

        internal string CalculateFingerprint()
        {
            EnsureDefaults();
            return Hash128.Compute(EditorJsonUtility.ToJson(this)).ToString();
        }

        private static bool TryValidatePathPrefix(
            string value,
            bool matchAnywhere,
            out string error)
        {
            error = string.Empty;
            string normalized = (value ?? string.Empty)
                .Replace('\\', '/')
                .Trim()
                .TrimEnd('/');
            if (string.IsNullOrEmpty(normalized))
            {
                error = "Path prefix is required.";
                return false;
            }

            normalized = matchAnywhere ? normalized.TrimStart('/') : normalized;
            if (!matchAnywhere && !string.Equals(
                    normalized,
                    "Assets",
                    StringComparison.OrdinalIgnoreCase) &&
                !normalized.StartsWith(
                    "Assets/",
                    StringComparison.OrdinalIgnoreCase))
            {
                error = "Path prefix must start at Assets/.";
                return false;
            }

            string[] segments = normalized.Split('/');
            for (int index = 0; index < segments.Length; index++)
            {
                string segment = segments[index];
                if (string.IsNullOrEmpty(segment) ||
                    string.Equals(segment, ".", StringComparison.Ordinal) ||
                    string.Equals(segment, "..", StringComparison.Ordinal))
                {
                    error = "Path prefix contains an invalid path segment.";
                    return false;
                }
            }

            return true;
        }

        private void OnEnable()
        {
            EnsureDefaults();
        }

        private void OnValidate()
        {
            EnsureDefaults();
        }

        [InitializeOnLoadMethod]
        private static void ScheduleActiveDependencyRegistration()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess())
            {
                return;
            }

            EditorApplication.delayCall -= RegisterActiveDependency;
            EditorApplication.delayCall += RegisterActiveDependency;
        }

        private static void RegisterActiveDependency()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess())
            {
                return;
            }

            string guid = string.Empty;
            if (TryGetActive(out OptimizationProjectConfig config))
            {
                string path = AssetDatabase.GetAssetPath(config);
                guid = AssetDatabase.AssetPathToGUID(path);
            }

            AssetDatabase.RegisterCustomDependency(
                ActiveConfigDependencyName,
                Hash128.Compute(guid ?? string.Empty));
        }
    }
}
