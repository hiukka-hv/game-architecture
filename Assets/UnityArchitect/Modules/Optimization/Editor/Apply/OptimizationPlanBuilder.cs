using System.Collections.Generic;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed class OptimizationPlanBuilder
    {
        public OptimizationModels.OptimizationPlan Build(
            OptimizationModels.AnalysisResult analysis)
        {
            if (analysis == null || analysis.Snapshot == null)
            {
                return null;
            }

            Dictionary<string, OptimizationAssetSnapshot.AssetRecord> records =
                IndexRecords(analysis.Snapshot);
            var changesByKey = new Dictionary<string,
                OptimizationModels.OptimizationPlanChange>(
                System.StringComparer.OrdinalIgnoreCase);
            for (int index = 0; index < analysis.Findings.Count; index++)
            {
                OptimizationModels.OptimizationFinding finding =
                    analysis.Findings[index];
                if (finding == null || finding.Proposal == null ||
                    !records.TryGetValue(
                        finding.AssetPath,
                        out OptimizationAssetSnapshot.AssetRecord record))
                {
                    continue;
                }

                AddProposal(changesByKey, finding, record);
            }

            var changes = new List<OptimizationModels.OptimizationPlanChange>(
                changesByKey.Values);
            changes.Sort(CompareChanges);
            return new OptimizationModels.OptimizationPlan(
                analysis.ConfigGuid,
                analysis.ConfigFingerprint,
                analysis.Snapshot.Platform,
                analysis.Snapshot.CapturedAtUtc,
                changes);
        }

        private static Dictionary<string, OptimizationAssetSnapshot.AssetRecord> IndexRecords(
            OptimizationAssetSnapshot snapshot)
        {
            var records = new Dictionary<string,
                OptimizationAssetSnapshot.AssetRecord>(
                System.StringComparer.OrdinalIgnoreCase);
            for (int index = 0;
                 index < snapshot.Assets.Count;
                 index++)
            {
                OptimizationAssetSnapshot.AssetRecord record =
                    snapshot.Assets[index];
                if (record != null &&
                    !string.IsNullOrEmpty(record.AssetPath))
                {
                    if (string.IsNullOrWhiteSpace(record.Guid) ||
                        string.IsNullOrWhiteSpace(record.StateFingerprint))
                    {
                        throw new System.InvalidOperationException(
                            "The snapshot has no stable identity for " +
                            $"{record.AssetPath}.");
                    }

                    records[record.AssetPath] = record;
                }
            }

            return records;
        }

        /// <summary>Adds one proposal, merging duplicates and rejecting conflicting ones.</summary>
        private static void AddProposal(
            Dictionary<string, OptimizationModels.OptimizationPlanChange> changesByKey,
            OptimizationModels.OptimizationFinding finding,
            OptimizationAssetSnapshot.AssetRecord record)
        {
            OptimizationModels.OptimizationChangeProposal proposal =
                finding.Proposal;
            if (proposal.ExpectedValue.Equals(proposal.DesiredValue))
            {
                return;
            }

            string key = BuildKey(
                record.Guid,
                proposal.Scope,
                proposal.PlatformName,
                proposal.Property);
            var candidate =
                new OptimizationModels.OptimizationPlanChange(
                finding.AssetPath,
                record.Guid,
                record.StateFingerprint,
                finding.AssetKind,
                finding.RuleId,
                finding.Safety,
                proposal.Property,
                proposal.Scope,
                proposal.ExpectedValue,
                proposal.DesiredValue,
                finding.Title,
                proposal.PlatformName);

            if (!changesByKey.TryGetValue(
                    key,
                    out OptimizationModels.OptimizationPlanChange
                        existing))
            {
                changesByKey.Add(key, candidate);
                return;
            }

            if (!existing.ExpectedValue.Equals(
                    candidate.ExpectedValue) ||
                !existing.DesiredValue.Equals(candidate.DesiredValue))
            {
                throw new System.InvalidOperationException(
                    "Conflicting optimization proposals target " +
                    $"{finding.AssetPath} / {proposal.Property}.");
            }

            if (candidate.Safety > existing.Safety)
            {
                changesByKey[key] = candidate;
            }
        }

        private static string BuildKey(
            string assetGuid,
            OptimizationModels.ImporterSettingScope scope,
            string platformName,
            OptimizationModels.ImporterProperty property)
        {
            return $"{assetGuid}|{scope}|{platformName}|{property}";
        }

        private static int CompareChanges(
            OptimizationModels.OptimizationPlanChange left,
            OptimizationModels.OptimizationPlanChange right)
        {
            int path = string.Compare(
                left.AssetPath,
                right.AssetPath,
                System.StringComparison.OrdinalIgnoreCase);
            if (path != 0)
            {
                return path;
            }

            int scope = left.Scope.CompareTo(right.Scope);
            if (scope != 0)
            {
                return scope;
            }

            int platform = string.CompareOrdinal(left.PlatformName, right.PlatformName);
            return platform != 0 ? platform : left.Property.CompareTo(right.Property);
        }
    }
}
