using System;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed class OptimizationRuleResolver
    {
        public OptimizationModels.OptimizationProfile Resolve(
            OptimizationProjectConfig config,
            string assetPath,
            OptimizationModels.AssetKind assetKind)
        {
            return Resolve(config, assetPath, assetKind, out _);
        }

        internal OptimizationModels.OptimizationProfile Resolve(
            OptimizationProjectConfig config, string assetPath,
            OptimizationModels.AssetKind assetKind, out string reason)
        {
            reason = "No matching configuration.";
            if (config == null || string.IsNullOrWhiteSpace(assetPath))
            {
                return null;
            }

            OptimizationModels.OptimizationPathRule bestRule = null;
            int bestLength = -1;

            for (int index = 0; index < config.PathRules.Count; index++)
            {
                OptimizationModels.OptimizationPathRule rule =
                    config.PathRules[index];
                int length = rule == null ? -1 : MatchedLength(rule, assetPath, assetKind);
                if (length < 0)
                {
                    continue;
                }

                if (rule.IsExcluded)
                {
                    reason = "Excluded by " + rule.PathPrefix;
                    return null;
                }
                if (length > bestLength ||
                    (length == bestLength && rule.IsExcluded))
                {
                    bestRule = rule;
                    bestLength = length;
                }
            }

            if (OptimizationAssetLabels.TryGetProfileId(assetPath, out string labelProfileId))
            {
                // A per-asset label wins over folder rules; an exclusion already returned above.
                reason = "Label: " + OptimizationAssetLabels.ProfilePrefix + labelProfileId;
                return config.FindProfile(labelProfileId);
            }

            if (bestRule != null)
            {
                reason = "Path rule: " + bestRule.PathPrefix;
                return bestRule.IsExcluded
                    ? null
                    : config.FindProfile(bestRule.ProfileId);
            }

            reason = "Default profile fallback.";
            return config.FindProfile(config.DefaultProfileId);
        }

        /// <summary>
        /// Length of the asset path up to the end of the matched folder, or -1 when the rule does not match, so the
        /// deepest matched folder wins whether a rule is a prefix or matches its folder anywhere.
        /// </summary>
        private static int MatchedLength(
            OptimizationModels.OptimizationPathRule rule,
            string assetPath,
            OptimizationModels.AssetKind assetKind)
        {
            if (rule.AssetKind != OptimizationModels.AssetKind.Unknown &&
                rule.AssetKind != assetKind)
            {
                return -1;
            }

            string prefix = Normalize(rule.PathPrefix);
            string path = Normalize(assetPath);
            if (string.IsNullOrEmpty(prefix) || string.IsNullOrEmpty(path))
            {
                return -1;
            }

            if (rule.MatchAnywhere)
            {
                string folder = "/" + prefix.TrimStart('/') + "/";
                int index = ("/" + path).LastIndexOf(folder, StringComparison.OrdinalIgnoreCase);
                return index < 0 ? -1 : index + folder.Length - 2;
            }

            bool matches = string.Equals(path, prefix, StringComparison.OrdinalIgnoreCase) ||
                           string.Equals(prefix, "Assets", StringComparison.OrdinalIgnoreCase) ||
                           path.StartsWith(prefix + "/", StringComparison.OrdinalIgnoreCase);
            return matches ? prefix.Length : -1;
        }

        private static string Normalize(string value)
        {
            return (value ?? string.Empty)
                .Replace('\\', '/')
                .Trim()
                .TrimEnd('/');
        }
    }
}
