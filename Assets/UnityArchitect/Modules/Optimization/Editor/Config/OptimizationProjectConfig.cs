using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    [CreateAssetMenu(
        fileName = "OptimizationProjectConfig",
        menuName = "Unity Architect/Optimization/Project Config")]
    public sealed class OptimizationProjectConfig : ScriptableObject
    {
        internal const string ActiveConfigObjectName =
            "com.unityarchitect.optimization.active-config";
        internal const string ActiveConfigDependencyName =
            "UnityArchitect.Optimization.ActiveConfig";

        [SerializeField]
        private bool importAutomationEnabled;

        [SerializeField]
        private string defaultProfileId =
            OptimizationDefaultProfiles.BalancedId;

        [SerializeField]
        private List<OptimizationModels.OptimizationProfile> profiles =
            new List<OptimizationModels.OptimizationProfile>();

        [SerializeField]
        private List<OptimizationModels.OptimizationPathRule> pathRules =
            new List<OptimizationModels.OptimizationPathRule>();

        public bool ApplyRulesOnImport => importAutomationEnabled;
        public string DefaultProfileId => defaultProfileId;
        public IReadOnlyList<OptimizationModels.OptimizationProfile>
            Profiles => profiles;
        public IReadOnlyList<OptimizationModels.OptimizationPathRule>
            PathRules => pathRules;

        internal void EnsureDefaults()
        {
            bool changed = false;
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

            if (pathRules == null)
            {
                pathRules = new List<OptimizationModels.OptimizationPathRule>();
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
