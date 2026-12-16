using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed partial class OptimizationImporterGateway
    {
        [Serializable]
        internal sealed class PlatformState
        {
            public int buildTarget;
            public int buildTargetGroup;
            public string importerPlatformName;

            public static PlatformState FromDescriptor(
                OptimizationModels.PlatformDescriptor descriptor)
            {
                if (descriptor == null)
                {
                    return null;
                }

                return new PlatformState
                {
                    buildTarget = (int)descriptor.Target,
                    buildTargetGroup = (int)descriptor.Group,
                    importerPlatformName =
                        descriptor.ImporterPlatformName ?? string.Empty
                };
            }

            public bool Matches(
                OptimizationModels.PlatformDescriptor descriptor)
            {
                return descriptor != null &&
                       buildTarget == (int)descriptor.Target &&
                       buildTargetGroup == (int)descriptor.Group &&
                       string.Equals(
                           importerPlatformName ?? string.Empty,
                           descriptor.ImporterPlatformName ?? string.Empty,
                           StringComparison.Ordinal);
            }
        }

        [Serializable]
        internal sealed class ValueState
        {
            public int kind;
            public bool booleanValue;
            public int integerValue;
            public float floatValue;

            public static ValueState FromModel(
                OptimizationModels.OptimizationPropertyValue value)
            {
                if (value == null)
                {
                    return null;
                }

                return new ValueState
                {
                    kind = (int)value.Kind,
                    booleanValue = value.BooleanValue,
                    integerValue = value.IntegerValue,
                    floatValue = value.FloatValue
                };
            }

            public OptimizationModels.OptimizationPropertyValue ToModel()
            {
                switch ((OptimizationModels.PropertyValueKind)kind)
                {
                    case OptimizationModels.PropertyValueKind.Boolean:
                        return OptimizationModels.OptimizationPropertyValue
                            .FromBoolean(booleanValue);
                    case OptimizationModels.PropertyValueKind.Integer:
                        return OptimizationModels.OptimizationPropertyValue
                            .FromInteger(integerValue);
                    case OptimizationModels.PropertyValueKind.Float:
                        return OptimizationModels.OptimizationPropertyValue
                            .FromFloat(floatValue);
                    default:
                        return null;
                }
            }

            public bool Matches(
                OptimizationModels.OptimizationPropertyValue value)
            {
                OptimizationModels.OptimizationPropertyValue stored =
                    ToModel();
                if (stored == null || value == null ||
                    stored.Kind != value.Kind)
                {
                    return false;
                }

                return stored.Kind ==
                       OptimizationModels.PropertyValueKind.Float
                    ? Math.Abs(stored.FloatValue - value.FloatValue) <= 0.0001f
                    : stored.Equals(value);
            }

        }

        [Serializable]
        internal sealed class PropertyState
        {
            public int property;
            public int scope;
            public string platformName;
            public ValueState beforeValue;
            public ValueState afterValue;

            public OptimizationModels.ImporterProperty Property =>
                (OptimizationModels.ImporterProperty)property;

            public OptimizationModels.ImporterSettingScope Scope =>
                (OptimizationModels.ImporterSettingScope)scope;
        }

        [Serializable]
        internal sealed class AssetState
        {
            public string assetGuid;
            public string assetPath;
            public int assetKind;
            public string preApplyFingerprint;
            public string postApplyFingerprint;
            public List<PropertyState> properties =
                new List<PropertyState>();

            public OptimizationModels.AssetKind AssetKind =>
                (OptimizationModels.AssetKind)assetKind;
        }

        [Serializable]
        internal sealed class RestorePointState
        {
            public int schemaVersion = RestorePointSchemaVersion;
            public string transactionId;
            public string createdAtUtc;
            public string committedAtUtc;
            public string restoredAtUtc;
            public string configGuid;
            public string configFingerprint;
            public bool isCommitted;
            public bool isRestored;
            public string failureMessage;
            public PlatformState platform;
            public List<AssetState> assets = new List<AssetState>();
        }
    }
}
