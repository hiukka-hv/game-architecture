using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    public static partial class OptimizationModels
    {
        internal sealed class OptimizationPlan
        {
            private readonly IReadOnlyList<OptimizationPlanChange> _changes;

            public OptimizationPlan(
                string configGuid,
                string configFingerprint,
                PlatformDescriptor platform,
                DateTime capturedAtUtc,
                IEnumerable<OptimizationPlanChange> changes)
            {
                ConfigGuid = configGuid;
                ConfigFingerprint = configFingerprint;
                Platform = platform ??
                    throw new ArgumentNullException(nameof(platform));
                CapturedAtUtc = capturedAtUtc;
                var copiedChanges = changes == null
                    ? new List<OptimizationPlanChange>()
                    : new List<OptimizationPlanChange>(changes);
                _changes = copiedChanges.AsReadOnly();
            }

            public string ConfigGuid { get; }
            public string ConfigFingerprint { get; }
            public PlatformDescriptor Platform { get; }
            public DateTime CapturedAtUtc { get; }
            public IReadOnlyList<OptimizationPlanChange> Changes => _changes;
        }
    }
}
