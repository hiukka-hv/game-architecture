using System;
using System.Collections.Generic;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed class OptimizationPlanBuilder
    {
        private readonly OptimizationRuleResolver _ruleResolver;

        public OptimizationPlanBuilder(
            OptimizationRuleResolver ruleResolver)
        {
            _ruleResolver = ruleResolver ??
                throw new ArgumentNullException(nameof(ruleResolver));
        }

        public IReadOnlyList<OptimizationModels.OptimizationChange> Build(
            OptimizationProjectConfig config,
            IReadOnlyList<OptimizationModels.OptimizationFinding> findings)
        {
            var changes =
                new List<OptimizationModels.OptimizationChange>();
            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (config == null || findings == null)
            {
                return changes;
            }

            for (int index = 0; index < findings.Count; index++)
            {
                OptimizationModels.OptimizationFinding finding =
                    findings[index];
                if (!TryGetChangeKind(finding, out
                        OptimizationModels.ChangeKind kind))
                {
                    continue;
                }

                string key = $"{finding.AssetPath}|{kind}";
                if (!keys.Add(key))
                {
                    continue;
                }

                OptimizationModels.OptimizationProfile profile =
                    _ruleResolver.Resolve(
                        config,
                        finding.AssetPath,
                        finding.AssetKind);
                if (profile == null)
                {
                    continue;
                }

                changes.Add(new OptimizationModels.OptimizationChange(
                    finding.AssetPath,
                    kind,
                    finding.Safety,
                    profile,
                    finding.Title));
            }

            return changes;
        }

        private static bool TryGetChangeKind(
            OptimizationModels.OptimizationFinding finding,
            out OptimizationModels.ChangeKind kind)
        {
            kind = default;
            if (finding == null ||
                string.IsNullOrEmpty(finding.AssetPath) ||
                finding.AssetKind == OptimizationModels.AssetKind.Build)
            {
                return false;
            }

            switch (finding.AssetKind)
            {
                case OptimizationModels.AssetKind.Texture:
                    kind = OptimizationModels.ChangeKind.TextureSettings;
                    return true;
                case OptimizationModels.AssetKind.Audio:
                    kind = OptimizationModels.ChangeKind.AudioSettings;
                    return true;
                default:
                    return false;
            }
        }
    }
}
