using System;
using System.Collections.Generic;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed class OptimizationAuditService
    {
        private readonly TextureOptimizationAnalyzer _textureAnalyzer = new TextureOptimizationAnalyzer();
        private readonly AudioOptimizationAnalyzer _audioAnalyzer = new AudioOptimizationAnalyzer();
        private readonly OptimizationInventoryService _inventoryService;
        private readonly OptimizationRuleResolver _ruleResolver;
        private readonly OptimizationSizeIntelligenceService
            _sizeIntelligenceService;

        public OptimizationAuditService(
            OptimizationInventoryService inventoryService,
            OptimizationRuleResolver ruleResolver)
        {
            _inventoryService = inventoryService ??
                throw new ArgumentNullException(nameof(inventoryService));
            _ruleResolver = ruleResolver ??
                throw new ArgumentNullException(nameof(ruleResolver));
            _sizeIntelligenceService =
                new OptimizationSizeIntelligenceService();
        }

        public OptimizationModels.AnalysisResult Analyze(
            OptimizationProjectConfig config,
            Func<string, float, bool> shouldCancel = null)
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

            if (!config.TryValidate(out string configError))
            {
                throw new InvalidOperationException(
                    "Optimization config is invalid: " + configError);
            }

            OptimizationAssetSnapshot snapshot = _inventoryService.Capture(shouldCancel, true);
            if (snapshot.Platform == null ||
                !snapshot.Platform.IsSupported)
            {
                throw new InvalidOperationException(
                    "The active build target has no verified optimizer " +
                    "platform adapter.");
            }
            var findings =
                new List<OptimizationModels.OptimizationFinding>();
            AnalyzeAssets(config, snapshot, findings);

            OptimizationSizeSnapshot sizeSnapshot =
                _sizeIntelligenceService.Analyze(
                    snapshot,
                    config,
                    findings);
            findings.Sort(CompareFindings);
            return new OptimizationModels.AnalysisResult(
                snapshot,
                findings,
                configGuid,
                configFingerprint,
                sizeSnapshot);
        }

        private void AnalyzeAssets(
            OptimizationProjectConfig config,
            OptimizationAssetSnapshot snapshot,
            List<OptimizationModels.OptimizationFinding> findings)
        {
            for (int index = 0; index < snapshot.Assets.Count; index++)
            {
                OptimizationAssetSnapshot.AssetRecord record =
                    snapshot.Assets[index];
                if (OptimizationAssetLabels.IsSkipped(record.AssetPath))
                {
                    findings.Add(CreateSkippedFinding(record));
                    continue;
                }

                OptimizationModels.OptimizationProfile profile =
                    _ruleResolver.Resolve(
                        config,
                        record.AssetPath,
                        record.AssetKind, out string policySource);
                if (profile == null)
                {
                    continue;
                }

                record.PolicySource = policySource;
                findings.AddRange(OptimizationImportPolicy.Evaluate(record, profile));
                _textureAnalyzer.AnalyzeObservations(record, findings);
                _audioAnalyzer.AnalyzeObservations(record, findings);
            }
        }

        private static OptimizationModels.OptimizationFinding CreateSkippedFinding(
            OptimizationAssetSnapshot.AssetRecord record)
        {
            return new OptimizationModels.OptimizationFinding(
                "import.policy.skipped-by-label", record.AssetPath, record.AssetKind,
                OptimizationModels.FindingSeverity.Information,
                OptimizationModels.ChangeSafety.ManualAction,
                OptimizationModels.EvidenceKind.Calculated,
                "Skipped by label",
                $"The asset has the '{OptimizationAssetLabels.SkipLabel}' label, so import policy and plans leave it unchanged.",
                0L, 0L);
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
