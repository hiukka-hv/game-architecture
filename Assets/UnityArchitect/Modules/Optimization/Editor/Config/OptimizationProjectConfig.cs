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
        internal const string ActiveConfigGuidKey =
            "UnityArchitect.Optimization.ActiveConfigGuid";

        [SerializeField]
        private bool applyRulesOnImport = true;

        [SerializeField]
        private string defaultProfileId =
            OptimizationDefaultProfiles.BalancedId;

        [SerializeField]
        private List<OptimizationModels.OptimizationProfile> profiles =
            new List<OptimizationModels.OptimizationProfile>();

        [SerializeField]
        private List<OptimizationModels.OptimizationPathRule> pathRules =
            new List<OptimizationModels.OptimizationPathRule>();

        public bool ApplyRulesOnImport => applyRulesOnImport;
        public string DefaultProfileId => defaultProfileId;
        public IReadOnlyList<OptimizationModels.OptimizationProfile>
            Profiles => profiles;
        public IReadOnlyList<OptimizationModels.OptimizationPathRule>
            PathRules => pathRules;

        internal void EnsureDefaults()
        {
            if (profiles == null)
            {
                profiles = new List<OptimizationModels.OptimizationProfile>();
            }

            if (profiles.Count == 0)
            {
                profiles.AddRange(OptimizationDefaultProfiles.Create());
            }

            if (pathRules == null)
            {
                pathRules = new List<OptimizationModels.OptimizationPathRule>();
            }

            if (string.IsNullOrWhiteSpace(defaultProfileId))
            {
                defaultProfileId = OptimizationDefaultProfiles.BalancedId;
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
            string guid = AssetDatabase.AssetPathToGUID(path);
            if (!string.IsNullOrEmpty(guid))
            {
                EditorPrefs.SetString(ActiveConfigGuidKey, guid);
            }
        }

        private void OnEnable()
        {
            EnsureDefaults();
        }

        private void OnValidate()
        {
            EnsureDefaults();
        }
    }
}
