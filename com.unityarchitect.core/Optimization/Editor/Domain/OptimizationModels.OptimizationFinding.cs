using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    public static partial class OptimizationModels
    {
        [Serializable]
        public sealed class OptimizationFinding
        {
            public OptimizationFinding(
                string ruleId,
                string assetPath,
                AssetKind assetKind,
                FindingSeverity severity,
                ChangeSafety safety,
                EvidenceKind evidenceKind,
                string title,
                string details,
                long currentBytes,
                long estimatedBytes)
                : this(
                    ruleId,
                    assetPath,
                    assetKind,
                    severity,
                    safety,
                    evidenceKind,
                    title,
                    details,
                    currentBytes,
                    estimatedBytes,
                    null)
            {
            }

            internal OptimizationFinding(
                string ruleId,
                string assetPath,
                AssetKind assetKind,
                FindingSeverity severity,
                ChangeSafety safety,
                EvidenceKind evidenceKind,
                string title,
                string details,
                long currentBytes,
                long estimatedBytes,
                OptimizationChangeProposal proposal)
            {
                RuleId = ruleId;
                AssetPath = assetPath;
                AssetKind = assetKind;
                Severity = severity;
                Safety = safety;
                EvidenceKind = evidenceKind;
                Title = title;
                Details = details;
                CurrentBytes = currentBytes;
                EstimatedBytes = estimatedBytes;
                Proposal = proposal;
            }

            public string RuleId { get; }
            public string AssetPath { get; }
            public AssetKind AssetKind { get; }
            public FindingSeverity Severity { get; }
            public ChangeSafety Safety { get; }
            public EvidenceKind EvidenceKind { get; }
            public string Title { get; }
            public string Details { get; }
            public long CurrentBytes { get; }
            public long EstimatedBytes { get; }
            public long EstimatedSavingsBytes =>
                Math.Max(0L, CurrentBytes - EstimatedBytes);
            internal OptimizationChangeProposal Proposal { get; }
        }
    }
}
