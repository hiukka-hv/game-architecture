using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    public static partial class OptimizationModels
    {
        internal sealed class OptimizationPropertyValue :
            IEquatable<OptimizationPropertyValue>
        {
            private OptimizationPropertyValue(
                PropertyValueKind kind,
                bool booleanValue,
                int integerValue,
                float floatValue)
            {
                Kind = kind;
                BooleanValue = booleanValue;
                IntegerValue = integerValue;
                FloatValue = floatValue;
            }

            public PropertyValueKind Kind { get; }
            public bool BooleanValue { get; }
            public int IntegerValue { get; }
            public float FloatValue { get; }

            public static OptimizationPropertyValue FromBoolean(bool value)
            {
                return new OptimizationPropertyValue(
                    PropertyValueKind.Boolean,
                    value,
                    0,
                    0f);
            }

            public static OptimizationPropertyValue FromInteger(int value)
            {
                return new OptimizationPropertyValue(
                    PropertyValueKind.Integer,
                    false,
                    value,
                    0f);
            }

            public static OptimizationPropertyValue FromFloat(float value)
            {
                return new OptimizationPropertyValue(
                    PropertyValueKind.Float,
                    false,
                    0,
                    value);
            }

            public bool Equals(OptimizationPropertyValue other)
            {
                if (ReferenceEquals(other, null) || Kind != other.Kind)
                {
                    return false;
                }

                switch (Kind)
                {
                    case PropertyValueKind.Boolean:
                        return BooleanValue == other.BooleanValue;
                    case PropertyValueKind.Integer:
                        return IntegerValue == other.IntegerValue;
                    case PropertyValueKind.Float:
                        return FloatValue.Equals(other.FloatValue);
                    default:
                        return false;
                }
            }

            public override bool Equals(object obj)
            {
                return Equals(obj as OptimizationPropertyValue);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = (int)Kind;
                    hash = (hash * 397) ^ BooleanValue.GetHashCode();
                    hash = (hash * 397) ^ IntegerValue;
                    hash = (hash * 397) ^ FloatValue.GetHashCode();
                    return hash;
                }
            }

            public string ToDisplayString(ImporterProperty property)
            {
                switch (property)
                {
                    case ImporterProperty.TextureCompression:
                        return ((TextureImporterCompression)IntegerValue)
                            .ToString();
                    case ImporterProperty.TextureCompressionQuality:
                        return IntegerValue + "%";
                    case ImporterProperty.TextureFormat:
                        return ((TextureImporterFormat)IntegerValue).ToString();
                    case ImporterProperty.AudioLoadType:
                        return ((AudioClipLoadType)IntegerValue).ToString();
                    case ImporterProperty.AudioCompressionFormat:
                        return ((AudioCompressionFormat)IntegerValue)
                            .ToString();
                    case ImporterProperty.AudioQuality:
                        return FloatValue.ToString("0.00");
                    case ImporterProperty.AudioSampleRateSetting:
                        return ((AudioSampleRateSetting)IntegerValue)
                            .ToString();
                    case ImporterProperty.AudioSampleRateOverride:
                        return IntegerValue + " Hz";
                    case ImporterProperty.TextureReadable:
                    case ImporterProperty.TextureOverrideEnabled:
                    case ImporterProperty.AudioForceToMono:
                    case ImporterProperty.AudioPreload:
                    case ImporterProperty.AudioLoadInBackground:
                        return BooleanValue ? "Enabled" : "Disabled";
                    default:
                        return IntegerValue.ToString();
                }
            }
        }
    }
}
