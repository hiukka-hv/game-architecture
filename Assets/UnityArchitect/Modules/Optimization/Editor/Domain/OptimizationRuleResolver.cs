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
                if (rule == null || !Matches(rule, assetPath, assetKind))
                {
                    continue;
                }

                int length = Normalize(rule.PathPrefix).Length;
                if (length > bestLength ||
                    (length == bestLength && rule.IsExcluded))
                {
                    bestRule = rule;
                    bestLength = length;
                }
            }

            if (bestRule != null)
            {
                return bestRule.IsExcluded
                    ? null
                    : config.FindProfile(bestRule.ProfileId);
            }

            return config.FindProfile(config.DefaultProfileId);
        }

        private static bool Matches(
            OptimizationModels.OptimizationPathRule rule,
            string assetPath,
            OptimizationModels.AssetKind assetKind)
        {
            if (rule.AssetKind != OptimizationModels.AssetKind.Unknown &&
                rule.AssetKind != assetKind)
            {
                return false;
            }

            string prefix = Normalize(rule.PathPrefix);
            string path = Normalize(assetPath);
            if (string.IsNullOrEmpty(prefix) || string.IsNullOrEmpty(path))
            {
                return false;
            }

            return string.Equals(
                       path,
                       prefix,
                       StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(
                       prefix,
                       "Assets",
                       StringComparison.OrdinalIgnoreCase) ||
                   path.StartsWith(
                       prefix + "/",
                       StringComparison.OrdinalIgnoreCase);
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
