using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    public static partial class OptimizationModels
    {
        internal sealed class OptimizationPlanChange
        {
            public OptimizationPlanChange(
                string assetPath,
                string assetGuid,
                string assetStateFingerprint,
                AssetKind assetKind,
                string ruleId,
                ChangeSafety safety,
                ImporterProperty property,
                ImporterSettingScope scope,
                OptimizationPropertyValue expectedValue,
                OptimizationPropertyValue desiredValue,
                string reason,
                string platformName = "")
            {
                PlatformName = platformName ?? string.Empty;
                AssetPath = assetPath;
                AssetGuid = assetGuid;
                AssetStateFingerprint = assetStateFingerprint;
                AssetKind = assetKind;
                RuleId = ruleId;
                Safety = safety;
                Property = property;
                Scope = scope;
                ExpectedValue = expectedValue;
                DesiredValue = desiredValue;
                Reason = reason;
            }

            public string AssetPath { get; }
            public string AssetGuid { get; }
            public string AssetStateFingerprint { get; }
            public AssetKind AssetKind { get; }
            public string RuleId { get; }
            public ChangeSafety Safety { get; }
            public ImporterProperty Property { get; }
            public ImporterSettingScope Scope { get; }
            public string PlatformName { get; }
            public OptimizationPropertyValue ExpectedValue { get; }
            public OptimizationPropertyValue DesiredValue { get; }
            public string Reason { get; }
            public string SelectionKey =>
                $"{AssetGuid}|{(int)Scope}|{PlatformName}|{(int)Property}";
        }
    }
}
