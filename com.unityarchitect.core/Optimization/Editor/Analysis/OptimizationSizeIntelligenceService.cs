using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed class OptimizationSizeIntelligenceService
    {
        private readonly BuildReportOptimizationAnalyzer _buildAnalyzer;

        public OptimizationSizeIntelligenceService()
            : this(new BuildReportOptimizationAnalyzer())
        {
        }

        internal OptimizationSizeIntelligenceService(
            BuildReportOptimizationAnalyzer buildAnalyzer)
        {
            _buildAnalyzer = buildAnalyzer ??
                throw new ArgumentNullException(nameof(buildAnalyzer));
        }

        internal OptimizationSizeSnapshot Analyze(
            OptimizationAssetSnapshot snapshot,
            OptimizationProjectConfig config,
            List<OptimizationModels.OptimizationFinding> findings)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            OptimizationSizeSnapshot.BuildMeasurement build =
                _buildAnalyzer.Capture(snapshot.Platform);
            config.TryResolveSizeBudget(
                snapshot.Platform,
                out OptimizationSizeSnapshot.Budget budget);
            return Analyze(snapshot, build, budget, findings);
        }

        internal OptimizationSizeSnapshot Analyze(
            OptimizationAssetSnapshot snapshot,
            OptimizationSizeSnapshot.BuildMeasurement build,
            OptimizationSizeSnapshot.Budget budget,
            List<OptimizationModels.OptimizationFinding> findings)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            if (build == null)
            {
                throw new ArgumentNullException(nameof(build));
            }

            if (budget == null)
            {
                throw new ArgumentNullException(nameof(budget));
            }

            var entries = new List<OptimizationSizeSnapshot.AssetEntry>();
            var inventoryPaths = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            var totals = new SizeTotals();

            for (int index = 0; index < snapshot.Assets.Count; index++)
            {
                AddInventoryEntry(snapshot.Assets[index], build, entries, inventoryPaths, totals);
            }

            if (build.IsAvailable && build.MatchesTarget &&
                build.HasPackedAssetDetails)
            {
                AddUnmappedPackedEntries(build, inventoryPaths, entries, totals);
            }

            entries.Sort(CompareEntries);
            var result = new OptimizationSizeSnapshot(
                entries,
                build,
                budget,
                totals.SourceBytes,
                totals.NativeBytes,
                totals.EstimatedBytes,
                totals.MappedPackedBytes,
                totals.MappedPackedAssetCount);
            AddBuildAndBudgetFindings(result, findings);
            return result;
        }

        private sealed class SizeTotals
        {
            public long SourceBytes;
            public long NativeBytes;
            public long EstimatedBytes;
            public long MappedPackedBytes;
            public int MappedPackedAssetCount;

            public void AddMapped(long packedBytes)
            {
                MappedPackedBytes = AddSaturated(MappedPackedBytes, packedBytes);
                MappedPackedAssetCount++;
            }
        }

        private static void AddInventoryEntry(
            OptimizationAssetSnapshot.AssetRecord record,
            OptimizationSizeSnapshot.BuildMeasurement build,
            List<OptimizationSizeSnapshot.AssetEntry> entries,
            HashSet<string> inventoryPaths,
            SizeTotals totals)
        {
            inventoryPaths.Add(record.AssetPath);
            long estimated = EstimateImportedBytes(record);
            long packedBytes = 0L;
            bool hasPacked = build.IsAvailable &&
                             build.MatchesTarget &&
                             build.HasPackedAssetDetails &&
                             build.TryGetPackedBytes(
                                 record.AssetPath,
                                 out packedBytes);

            entries.Add(new OptimizationSizeSnapshot.AssetEntry(
                record.AssetPath,
                record.Guid,
                record.AssetKind,
                record.SourceBytes,
                record.NativeMemoryBytes,
                estimated,
                hasPacked,
                packedBytes));
            totals.SourceBytes = AddSaturated(totals.SourceBytes, record.SourceBytes);
            totals.NativeBytes = AddSaturated(totals.NativeBytes, record.NativeMemoryBytes);
            totals.EstimatedBytes = AddSaturated(totals.EstimatedBytes, estimated);
            if (hasPacked)
            {
                totals.AddMapped(packedBytes);
            }
        }

        private static void AddUnmappedPackedEntries(
            OptimizationSizeSnapshot.BuildMeasurement build,
            HashSet<string> inventoryPaths,
            List<OptimizationSizeSnapshot.AssetEntry> entries,
            SizeTotals totals)
        {
            foreach (KeyValuePair<string, long> pair in
                     build.PackedBytesByPath)
            {
                if (inventoryPaths.Contains(pair.Key))
                {
                    continue;
                }

                entries.Add(new OptimizationSizeSnapshot.AssetEntry(
                    pair.Key,
                    string.Empty,
                    OptimizationModels.AssetKind.Unknown,
                    0L,
                    0L,
                    0L,
                    true,
                    pair.Value));
                totals.AddMapped(pair.Value);
            }
        }

        private static long EstimateImportedBytes(
            OptimizationAssetSnapshot.AssetRecord record)
        {
            switch (record.AssetKind)
            {
                case OptimizationModels.AssetKind.Texture:
                    return TextureSizeEstimator.EstimateImportedBytes(record);
                case OptimizationModels.AssetKind.Audio:
                    // Codec output cannot be inferred from source file bytes or quality.
                    return 0L;
                default:
                    return 0L;
            }
        }

        private static void AddBuildAndBudgetFindings(
            OptimizationSizeSnapshot snapshot,
            List<OptimizationModels.OptimizationFinding> findings)
        {
            if (findings == null)
            {
                return;
            }

            OptimizationSizeSnapshot.BuildMeasurement build = snapshot.Build;
            OptimizationSizeSnapshot.Budget budget = snapshot.ActiveBudget;
            if (build.IsAvailable)
            {
                findings.Add(new OptimizationModels.OptimizationFinding(
                    build.MatchesTarget
                        ? "size.build.measured"
                        : "size.build.target-mismatch",
                    "BuildReport/" + build.Target,
                    OptimizationModels.AssetKind.Build,
                    OptimizationModels.FindingSeverity.Information,
                    OptimizationModels.ChangeSafety.ManualAction,
                    OptimizationModels.EvidenceKind.Measured,
                    build.MatchesTarget
                        ? "Latest measured build output"
                        : "Latest BuildReport targets another platform",
                    build.Status,
                    build.TotalBytes,
                    build.TotalBytes));
            }

            if (!budget.IsEnabled)
            {
                return;
            }

            if (!build.IsAvailable || !build.MatchesTarget)
            {
                findings.Add(CreateManualFinding(
                    "size.budget.report-required",
                    "Matching build measurement required",
                    "Run a successful build for the active target before " +
                    "evaluating its configured size budget."));
                return;
            }

            AddAggregateBudgetFinding(
                findings,
                "size.budget.total-build",
                "Total build size exceeds budget",
                "Measured build output",
                build.TotalBytes,
                budget.TotalBuildBytes);

            bool needsPackedDetails = budget.TextureTotalBytes > 0L ||
                                      budget.AudioTotalBytes > 0L ||
                                      budget.SingleAssetBytes > 0L;
            if (needsPackedDetails && !build.HasPackedAssetDetails)
            {
                findings.Add(CreateManualFinding(
                    "size.budget.packed-details-required",
                    "Detailed packed-asset measurement required",
                    "The build total is measured, but packed asset details " +
                    "are unavailable. Run a build with " +
                    "BuildOptions.DetailedBuildReport to evaluate texture, " +
                    "audio, and single-asset budgets."));
                return;
            }

            AddPackedBudgetFindings(snapshot, budget, findings);
        }

        private static void AddPackedBudgetFindings(
            OptimizationSizeSnapshot snapshot,
            OptimizationSizeSnapshot.Budget budget,
            List<OptimizationModels.OptimizationFinding> findings)
        {
            long textureBytes = SumPackedBytes(
                snapshot.Assets,
                OptimizationModels.AssetKind.Texture);
            long audioBytes = SumPackedBytes(
                snapshot.Assets,
                OptimizationModels.AssetKind.Audio);
            AddAggregateBudgetFinding(
                findings,
                "size.budget.mapped-textures",
                "Mapped texture packed contribution exceeds budget",
                "Mapped project texture packed contribution " +
                "(pre-compression)",
                textureBytes,
                budget.TextureTotalBytes);
            AddAggregateBudgetFinding(
                findings,
                "size.budget.mapped-audio",
                "Mapped audio packed contribution exceeds budget",
                "Mapped project audio packed contribution " +
                "(pre-compression)",
                audioBytes,
                budget.AudioTotalBytes);

            if (budget.SingleAssetBytes <= 0L)
            {
                return;
            }

            for (int index = 0; index < snapshot.Assets.Count; index++)
            {
                OptimizationSizeSnapshot.AssetEntry entry =
                    snapshot.Assets[index];
                if (!entry.HasPackedMeasurement ||
                    entry.PackedBytes <= budget.SingleAssetBytes)
                {
                    continue;
                }

                findings.Add(new OptimizationModels.OptimizationFinding(
                    "size.budget.single-asset",
                    entry.AssetPath,
                    entry.AssetKind,
                    OptimizationModels.FindingSeverity.Warning,
                    OptimizationModels.ChangeSafety.ManualAction,
                    OptimizationModels.EvidenceKind.Measured,
                    "Packed asset exceeds budget",
                    "Measured pre-compression packed contribution exceeds " +
                    "the configured single-asset limit.",
                    entry.PackedBytes,
                    budget.SingleAssetBytes));
            }
        }

        private static void AddAggregateBudgetFinding(
            List<OptimizationModels.OptimizationFinding> findings,
            string ruleId,
            string title,
            string measurementName,
            long measuredBytes,
            long budgetBytes)
        {
            if (budgetBytes <= 0L || measuredBytes <= budgetBytes)
            {
                return;
            }

            findings.Add(new OptimizationModels.OptimizationFinding(
                ruleId,
                measurementName,
                OptimizationModels.AssetKind.Build,
                OptimizationModels.FindingSeverity.Warning,
                OptimizationModels.ChangeSafety.ManualAction,
                OptimizationModels.EvidenceKind.Measured,
                title,
                measurementName + " is above its configured size limit.",
                measuredBytes,
                budgetBytes));
        }

        private static OptimizationModels.OptimizationFinding
            CreateManualFinding(
                string ruleId,
                string title,
                string details)
        {
            return new OptimizationModels.OptimizationFinding(
                ruleId,
                "BuildReport",
                OptimizationModels.AssetKind.Build,
                OptimizationModels.FindingSeverity.Warning,
                OptimizationModels.ChangeSafety.ManualAction,
                OptimizationModels.EvidenceKind.Calculated,
                title,
                details,
                0L,
                0L);
        }

        private static long SumPackedBytes(
            IReadOnlyList<OptimizationSizeSnapshot.AssetEntry> entries,
            OptimizationModels.AssetKind kind)
        {
            long total = 0L;
            for (int index = 0; index < entries.Count; index++)
            {
                OptimizationSizeSnapshot.AssetEntry entry = entries[index];
                if (entry.AssetKind == kind && entry.HasPackedMeasurement)
                {
                    total = AddSaturated(total, entry.PackedBytes);
                }
            }

            return total;
        }

        private static int CompareEntries(
            OptimizationSizeSnapshot.AssetEntry left,
            OptimizationSizeSnapshot.AssetEntry right)
        {
            int packed = right.HasPackedMeasurement.CompareTo(
                left.HasPackedMeasurement);
            if (packed != 0)
            {
                return packed;
            }

            int impact = right.ImpactBytes.CompareTo(left.ImpactBytes);
            return impact != 0
                ? impact
                : string.Compare(
                    left.AssetPath,
                    right.AssetPath,
                    StringComparison.OrdinalIgnoreCase);
        }

        private static long AddSaturated(long left, long right)
        {
            long safeRight = Math.Max(0L, right);
            return left >= long.MaxValue - safeRight
                ? long.MaxValue
                : left + safeRight;
        }
    }
}
