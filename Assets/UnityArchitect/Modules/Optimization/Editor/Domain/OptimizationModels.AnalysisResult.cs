using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    public static partial class OptimizationModels
    {
        [Serializable]
        public sealed class AnalysisResult
        {
            private readonly List<OptimizationFinding> _findings;

            public AnalysisResult(
                OptimizationAssetSnapshot snapshot,
                List<OptimizationFinding> findings)
                : this(snapshot, findings, string.Empty, string.Empty)
            {
            }

            internal AnalysisResult(
                OptimizationAssetSnapshot snapshot,
                List<OptimizationFinding> findings,
                string configGuid,
                string configFingerprint)
                : this(
                    snapshot,
                    findings,
                    configGuid,
                    configFingerprint,
                    null)
            {
            }

            internal AnalysisResult(
                OptimizationAssetSnapshot snapshot,
                List<OptimizationFinding> findings,
                string configGuid,
                string configFingerprint,
                OptimizationSizeSnapshot sizeSnapshot)
            {
                Snapshot = snapshot;
                _findings = findings ?? new List<OptimizationFinding>();
                ConfigGuid = configGuid ?? string.Empty;
                ConfigFingerprint = configFingerprint ?? string.Empty;
                SizeSnapshot = sizeSnapshot;
            }

            public OptimizationAssetSnapshot Snapshot { get; }
            public IReadOnlyList<OptimizationFinding> Findings => _findings;
            internal string ConfigGuid { get; }
            internal string ConfigFingerprint { get; }
            internal OptimizationSizeSnapshot SizeSnapshot { get; }
        }
    }
}
