using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed partial class OptimizationImporterGateway
    {
        internal bool TryReadProperty(
            AssetImporter importer,
            OptimizationModels.ImporterProperty property,
            OptimizationModels.ImporterSettingScope scope,
            PlatformState platform,
            out OptimizationModels.OptimizationPropertyValue value,
            out string error)
        {
            value = null;
            error = string.Empty;

            if (!TryValidatePropertyRequest(
                    importer,
                    property,
                    scope,
                    platform,
                    out error))
            {
                return false;
            }

            try
            {
                if (importer is TextureImporter textureImporter)
                {
                    return TryReadTextureProperty(
                        textureImporter,
                        property,
                        scope,
                        platform,
                        out value,
                        out error);
                }

                if (importer is AudioImporter audioImporter)
                {
                    return TryReadAudioProperty(
                        audioImporter,
                        property,
                        scope,
                        platform,
                        out value,
                        out error);
                }

                error = "Unsupported importer type.";
                return false;
            }
            catch (Exception exception)
            {
                error = $"Could not read importer property {property}: " +
                        exception.Message;
                return false;
            }
        }

        private static bool TryReadTextureProperty(
            TextureImporter importer,
            OptimizationModels.ImporterProperty property,
            OptimizationModels.ImporterSettingScope scope,
            PlatformState platform,
            out OptimizationModels.OptimizationPropertyValue value,
            out string error)
        {
            value = null;
            error = string.Empty;
            TextureImporterPlatformSettings platformSettings = null;
            if (scope == OptimizationModels.ImporterSettingScope.NamedPlatformOverride)
            {
                // A named override may not exist yet: its stored values and overridden flag are read as-is.
                platformSettings = importer.GetPlatformTextureSettings(platform.importerPlatformName);
                if (property == OptimizationModels.ImporterProperty.TextureOverrideEnabled)
                {
                    value = OptimizationModels.OptimizationPropertyValue.FromBoolean(platformSettings.overridden);
                    return true;
                }
            }
            else if (scope ==
                OptimizationModels.ImporterSettingScope.PlatformOverride)
            {
                platformSettings = importer.GetPlatformTextureSettings(
                    platform.importerPlatformName);
                if (platformSettings == null || !platformSettings.overridden)
                {
                    error = "The captured texture platform override no " +
                            "longer exists.";
                    return false;
                }
            }

            switch (property)
            {
                case OptimizationModels.ImporterProperty.TextureReadable:
                    value = OptimizationModels.OptimizationPropertyValue
                        .FromBoolean(importer.isReadable);
                    return true;
                case OptimizationModels.ImporterProperty.TextureFormat:
                    if (platformSettings == null)
                    {
                        error = "Texture format has no shared default " +
                                "importer setting.";
                        return false;
                    }

                    value = OptimizationModels.OptimizationPropertyValue
                        .FromInteger((int)platformSettings.format);
                    return true;
                default:
                    return TryReadTextureSize(importer, platformSettings, property, out value, out error);
            }
        }

        private static bool TryReadTextureSize(
            TextureImporter importer,
            TextureImporterPlatformSettings platformSettings,
            OptimizationModels.ImporterProperty property,
            out OptimizationModels.OptimizationPropertyValue value,
            out string error)
        {
            value = null;
            error = string.Empty;
            switch (property)
            {
                case OptimizationModels.ImporterProperty.TextureMaxSize:
                    value = OptimizationModels.OptimizationPropertyValue
                        .FromInteger(platformSettings == null
                            ? importer.maxTextureSize
                            : platformSettings.maxTextureSize);
                    return true;
                case OptimizationModels.ImporterProperty.TextureCompression:
                    value = OptimizationModels.OptimizationPropertyValue
                        .FromInteger((int)(platformSettings == null
                            ? importer.textureCompression
                            : platformSettings.textureCompression));
                    return true;
                case OptimizationModels.ImporterProperty
                    .TextureCompressionQuality:
                    value = OptimizationModels.OptimizationPropertyValue
                        .FromInteger(platformSettings == null
                            ? importer.compressionQuality
                            : platformSettings.compressionQuality);
                    return true;
                default:
                    error = $"Property {property} does not belong to a " +
                            "texture importer.";
                    return false;
            }
        }

        private static bool TryReadAudioProperty(
            AudioImporter importer,
            OptimizationModels.ImporterProperty property,
            OptimizationModels.ImporterSettingScope scope,
            PlatformState platform,
            out OptimizationModels.OptimizationPropertyValue value,
            out string error)
        {
            value = null;
            error = string.Empty;
            switch (property)
            {
                case OptimizationModels.ImporterProperty.AudioForceToMono:
                    value = OptimizationModels.OptimizationPropertyValue.FromBoolean(importer.forceToMono);
                    return true;
                case OptimizationModels.ImporterProperty.AudioLoadInBackground:
                    value = OptimizationModels.OptimizationPropertyValue.FromBoolean(importer.loadInBackground);
                    return true;
            }

            AudioImporterSampleSettings settings;
            if (scope ==
                OptimizationModels.ImporterSettingScope.PlatformOverride)
            {
                BuildTargetGroup group =
                    (BuildTargetGroup)platform.buildTargetGroup;
                if (!importer.ContainsSampleSettingsOverride(group))
                {
                    error = "The captured audio platform override no longer " +
                            "exists.";
                    return false;
                }

                settings = importer.GetOverrideSampleSettings(group);
            }
            else
            {
                settings = importer.defaultSampleSettings;
            }

            return TryReadAudioSetting(settings, property, out value, out error);
        }

        private static bool TryReadAudioSetting(
            AudioImporterSampleSettings settings,
            OptimizationModels.ImporterProperty property,
            out OptimizationModels.OptimizationPropertyValue value,
            out string error)
        {
            value = null;
            error = string.Empty;
            switch (property)
            {
                case OptimizationModels.ImporterProperty.AudioLoadType:
                    value = OptimizationModels.OptimizationPropertyValue
                        .FromInteger((int)settings.loadType);
                    return true;
                case OptimizationModels.ImporterProperty
                    .AudioCompressionFormat:
                    value = OptimizationModels.OptimizationPropertyValue
                        .FromInteger((int)settings.compressionFormat);
                    return true;
                case OptimizationModels.ImporterProperty.AudioQuality:
                    value = OptimizationModels.OptimizationPropertyValue
                        .FromFloat(settings.quality);
                    return true;
                case OptimizationModels.ImporterProperty
                    .AudioSampleRateSetting:
                    value = OptimizationModels.OptimizationPropertyValue
                        .FromInteger((int)settings.sampleRateSetting);
                    return true;
                case OptimizationModels.ImporterProperty
                    .AudioSampleRateOverride:
                    if (settings.sampleRateOverride > int.MaxValue)
                    {
                        error = "Audio sample-rate override exceeds the " +
                                "supported transaction range.";
                        return false;
                    }

                    value = OptimizationModels.OptimizationPropertyValue
                        .FromInteger((int)settings.sampleRateOverride);
                    return true;
                case OptimizationModels.ImporterProperty.AudioPreload:
                    value = OptimizationModels.OptimizationPropertyValue.FromBoolean(settings.preloadAudioData);
                    return true;
                default:
                    error = $"Property {property} does not belong to an " +
                            "audio importer.";
                    return false;
            }
        }

        private static bool TryFindAudioSampleRatePair(
            IReadOnlyList<PropertyState> properties,
            int propertyIndex,
            out int sampleRateSettingIndex,
            out int sampleRateOverrideIndex)
        {
            sampleRateSettingIndex = -1;
            sampleRateOverrideIndex = -1;
            if (properties == null || propertyIndex < 0 ||
                propertyIndex >= properties.Count)
            {
                return false;
            }

            PropertyState property = properties[propertyIndex];
            if (property == null ||
                (property.Property != OptimizationModels.ImporterProperty
                     .AudioSampleRateSetting &&
                 property.Property != OptimizationModels.ImporterProperty
                     .AudioSampleRateOverride))
            {
                return false;
            }

            for (int index = 0; index < properties.Count; index++)
            {
                PropertyState candidate = properties[index];
                if (candidate == null || candidate.Scope != property.Scope)
                {
                    continue;
                }

                if (candidate.Property == OptimizationModels.ImporterProperty
                        .AudioSampleRateSetting)
                {
                    sampleRateSettingIndex = index;
                }
                else if (candidate.Property ==
                         OptimizationModels.ImporterProperty
                             .AudioSampleRateOverride)
                {
                    sampleRateOverrideIndex = index;
                }
            }

            return sampleRateSettingIndex >= 0 &&
                   sampleRateOverrideIndex >= 0;
        }
    }
}
