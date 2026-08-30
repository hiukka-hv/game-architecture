using System;
using System.Collections.Generic;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed class OptimizationAuditService
    {
        private readonly OptimizationInventoryService _inventoryService;
        private readonly OptimizationRuleResolver _ruleResolver;
        private readonly TextureOptimizationAnalyzer _textureAnalyzer;
        private readonly AudioOptimizationAnalyzer _audioAnalyzer;
        private readonly BuildReportOptimizationAnalyzer _buildAnalyzer;

        public OptimizationAuditService(
            OptimizationInventoryService inventoryService,
            OptimizationRuleResolver ruleResolver)
        {
            _inventoryService = inventoryService ??
                throw new ArgumentNullException(nameof(inventoryService));
            _ruleResolver = ruleResolver ??
                throw new ArgumentNullException(nameof(ruleResolver));
            _textureAnalyzer = new TextureOptimizationAnalyzer();
            _audioAnalyzer = new AudioOptimizationAnalyzer();
            _buildAnalyzer = new BuildReportOptimizationAnalyzer();
        }

        public OptimizationModels.AnalysisResult Analyze(
            OptimizationProjectConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            if (!config.TryGetIdentity(
                    out string configGuid,
                    out string configFingerprint))
            {
                throw new InvalidOperationException(
                    "Save the optimization config asset and its pending " +
                    "changes before analyzing.");
            }

            config.EnsureDefaults();
            for (int index = 0; index < config.Profiles.Count; index++)
            {
                OptimizationModels.OptimizationProfile profile =
                    config.Profiles[index];
                if (profile == null || !profile.TryValidate(out string error))
                {
                    throw new InvalidOperationException(
                        $"Optimization profile at index {index} is invalid: " +
                        (profile == null ? "Profile is missing." : error));
                }
            }

            OptimizationAssetSnapshot snapshot = _inventoryService.Capture();
            if (snapshot.Platform == null ||
                !snapshot.Platform.IsSupported)
            {
                throw new InvalidOperationException(
                    "The active build target has no verified optimizer " +
                    "platform adapter.");
            }
            var findings =
                new List<OptimizationModels.OptimizationFinding>();

            for (int index = 0; index < snapshot.Assets.Count; index++)
            {
                OptimizationAssetSnapshot.AssetRecord record =
                    snapshot.Assets[index];
                OptimizationModels.OptimizationProfile profile =
                    _ruleResolver.Resolve(
                        config,
                        record.AssetPath,
                        record.AssetKind);
                if (profile == null)
                {
                    continue;
                }

                _textureAnalyzer.Analyze(record, profile, findings);
                _audioAnalyzer.Analyze(record, profile, findings);
            }

            _buildAnalyzer.Analyze(findings);
            findings.Sort(CompareFindings);
            return new OptimizationModels.AnalysisResult(
                snapshot,
                findings,
                configGuid,
                configFingerprint);
        }

        private static int CompareFindings(
            OptimizationModels.OptimizationFinding left,
            OptimizationModels.OptimizationFinding right)
        {
            int severity = right.Severity.CompareTo(left.Severity);
            return severity != 0
                ? severity
                : string.Compare(
                    left.AssetPath,
                    right.AssetPath,
                    StringComparison.OrdinalIgnoreCase);
        }
    }
}
