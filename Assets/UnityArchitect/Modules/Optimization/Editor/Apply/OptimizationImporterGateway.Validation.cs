using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed partial class OptimizationImporterGateway
    {
        private static bool TryValidatePropertyRequest(
            AssetImporter importer,
            OptimizationModels.ImporterProperty property,
            OptimizationModels.ImporterSettingScope scope,
            PlatformState platform,
            out string error)
        {
            error = string.Empty;
            if (importer == null)
            {
                error = "Importer is missing.";
                return false;
            }

            if (!Enum.IsDefined(typeof(OptimizationModels.ImporterProperty),
                    property) ||
                property == OptimizationModels.ImporterProperty.None)
            {
                error = $"Unsupported importer property {property}.";
                return false;
            }

            if (!Enum.IsDefined(
                    typeof(OptimizationModels.ImporterSettingScope),
                    scope))
            {
                error = $"Unsupported importer setting scope {scope}.";
                return false;
            }

            if (property == OptimizationModels.ImporterProperty.TextureFormat &&
                scope == OptimizationModels.ImporterSettingScope.Default)
            {
                error = "Texture format requires a target platform override.";
                return false;
            }

            if (property == OptimizationModels.ImporterProperty.TextureOverrideEnabled &&
                scope != OptimizationModels.ImporterSettingScope.NamedPlatformOverride)
            {
                error = "Texture override state requires a named platform scope.";
                return false;
            }

            if (scope == OptimizationModels.ImporterSettingScope.NamedPlatformOverride &&
                !(importer is TextureImporter))
            {
                error = "Named platform overrides apply to textures only.";
                return false;
            }

            if (scope != OptimizationModels.ImporterSettingScope.Default &&
                !TryValidatePlatformScope(importer, property, platform, out error))
            {
                return false;
            }

            bool textureProperty = IsTextureProperty(property);
            if (textureProperty != (importer is TextureImporter))
            {
                error = $"Property {property} does not match importer type " +
                        $"{importer.GetType().Name}.";
                return false;
            }

            return true;
        }

        private static bool TryValidatePlatformScope(
            AssetImporter importer,
            OptimizationModels.ImporterProperty property,
            PlatformState platform,
            out string error)
        {
            error = string.Empty;
            if (platform == null ||
                platform.buildTargetGroup ==
                (int)BuildTargetGroup.Unknown)
            {
                error = "The captured platform group is invalid.";
                return false;
            }

            if (importer is TextureImporter &&
                string.IsNullOrEmpty(platform.importerPlatformName))
            {
                error = "The captured texture platform name is empty.";
                return false;
            }

            if (property ==
                OptimizationModels.ImporterProperty.TextureReadable)
            {
                error = "Texture readability has no platform override.";
                return false;
            }

            if (IsAudioImporterProperty(property))
            {
                error = $"{property} has no platform override.";
                return false;
            }

            return true;
        }

        /// <summary>
        /// Returns the platform a property is read and written against: the transaction platform, or for a
        /// named platform override the build target that owns that importer platform name.
        /// </summary>
        internal static PlatformState ResolvePropertyPlatform(PlatformState transactionPlatform, PropertyState property)
        {
            if (property == null ||
                property.Scope != OptimizationModels.ImporterSettingScope.NamedPlatformOverride)
            {
                return transactionPlatform;
            }

            if (!OptimizationPlatformResolver.TryResolveImporterPlatform(property.platformName, out BuildTarget target))
            {
                return null;
            }

            return new PlatformState
            {
                buildTarget = (int)target,
                buildTargetGroup = (int)BuildPipeline.GetBuildTargetGroup(target),
                importerPlatformName = property.platformName
            };
        }

        private static bool TryValidateValue(
            OptimizationModels.ImporterProperty property,
            ValueState value,
            out string error)
        {
            if (value == null || value.ToModel() == null)
            {
                error = $"Property {property} has no valid value.";
                return false;
            }

            if (value.kind != (int)GetExpectedValueKind(property))
            {
                error = $"Property {property} has the wrong value kind.";
                return false;
            }

            error = GetValueRangeError(property, value) ?? string.Empty;
            return error.Length == 0;
        }

        private static OptimizationModels.PropertyValueKind GetExpectedValueKind(
            OptimizationModels.ImporterProperty property)
        {
            switch (property)
            {
                case OptimizationModels.ImporterProperty.TextureReadable:
                case OptimizationModels.ImporterProperty.TextureOverrideEnabled:
                case OptimizationModels.ImporterProperty.AudioForceToMono:
                case OptimizationModels.ImporterProperty.AudioPreload:
                case OptimizationModels.ImporterProperty.AudioLoadInBackground:
                    return OptimizationModels.PropertyValueKind.Boolean;
                case OptimizationModels.ImporterProperty.AudioQuality:
                    return OptimizationModels.PropertyValueKind.Float;
                default:
                    return OptimizationModels.PropertyValueKind.Integer;
            }
        }

        /// <summary>Returns why the value is out of range for the property, or null when it is acceptable.</summary>
        private static string GetValueRangeError(OptimizationModels.ImporterProperty property, ValueState value)
        {
            int number = value.integerValue;

            switch (property)
            {
                case OptimizationModels.ImporterProperty.TextureMaxSize:
                    return number <= 0 || !Mathf.IsPowerOfTwo(number)
                        ? "Texture max size must be a positive power of two."
                        : null;
                case OptimizationModels.ImporterProperty.TextureCompression:
                    return UndefinedEnum(typeof(TextureImporterCompression), number, "Texture compression value is invalid.");
                case OptimizationModels.ImporterProperty.TextureCompressionQuality:
                    return number < 0 || number > 100 ? "Texture compression quality must be 0 to 100." : null;
                case OptimizationModels.ImporterProperty.TextureFormat:
                    return UndefinedEnum(typeof(TextureImporterFormat), number, "Texture format value is invalid.");
                case OptimizationModels.ImporterProperty.AudioLoadType:
                    return UndefinedEnum(typeof(AudioClipLoadType), number, "Audio load type value is invalid.");
                case OptimizationModels.ImporterProperty.AudioCompressionFormat:
                    return UndefinedEnum(
                        typeof(AudioCompressionFormat),
                        number,
                        "Audio compression format value is invalid.");
                case OptimizationModels.ImporterProperty.AudioSampleRateSetting:
                    return UndefinedEnum(typeof(AudioSampleRateSetting), number, "Audio sample-rate setting is invalid.");
                case OptimizationModels.ImporterProperty.AudioSampleRateOverride:
                    return number < 0 ? "Audio sample-rate override cannot be negative." : null;
                case OptimizationModels.ImporterProperty.AudioQuality:
                    return float.IsNaN(value.floatValue) ||
                           float.IsInfinity(value.floatValue) ||
                           value.floatValue < 0f ||
                           value.floatValue > 1f
                        ? "Audio quality must be between zero and one."
                        : null;
                default:
                    return null;
            }
        }

        private static string UndefinedEnum(Type enumType, int value, string message)
        {
            return Enum.IsDefined(enumType, value) ? null : message;
        }

        private static bool TryValidateAudioSampleRateCombination(
            AudioSampleRateSetting setting,
            uint sampleRateOverride,
            out string error)
        {
            error = string.Empty;
            if (setting == AudioSampleRateSetting.OverrideSampleRate &&
                sampleRateOverride == 0u)
            {
                error = "Audio sample-rate override must be positive when " +
                        "Override Sample Rate is selected.";
                return false;
            }

            return true;
        }

        private static bool ImporterMatchesKind(
            AssetImporter importer,
            OptimizationModels.AssetKind assetKind)
        {
            switch (assetKind)
            {
                case OptimizationModels.AssetKind.Texture:
                    return importer is TextureImporter;
                case OptimizationModels.AssetKind.Audio:
                    return importer is AudioImporter;
                default:
                    return false;
            }
        }

        /// <summary>Audio settings stored on the importer itself, with no per-platform value.</summary>
        internal static bool IsAudioImporterProperty(OptimizationModels.ImporterProperty property)
        {
            return property == OptimizationModels.ImporterProperty.AudioForceToMono ||
                   property == OptimizationModels.ImporterProperty.AudioLoadInBackground;
        }

        private static bool IsTextureProperty(
            OptimizationModels.ImporterProperty property)
        {
            return property ==
                       OptimizationModels.ImporterProperty.TextureReadable ||
                   property ==
                       OptimizationModels.ImporterProperty.TextureMaxSize ||
                   property == OptimizationModels.ImporterProperty
                       .TextureCompression ||
                   property == OptimizationModels.ImporterProperty
                       .TextureCompressionQuality ||
                   property == OptimizationModels.ImporterProperty
                       .TextureFormat ||
                   property == OptimizationModels.ImporterProperty
                       .TextureOverrideEnabled;
        }
    }
}
