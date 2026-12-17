using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed partial class OptimizationImporterGateway
    {
        private static bool TryWriteAudioSampleRatePair(
            AssetImporter importer,
            OptimizationModels.ImporterSettingScope scope,
            PlatformState platform,
            ValueState sampleRateSetting,
            ValueState sampleRateOverride,
            out string error)
        {
            error = string.Empty;
            if (!(importer is AudioImporter audioImporter) ||
                !TryValidateSampleRateRequest(
                    importer,
                    scope,
                    platform,
                    sampleRateSetting,
                    sampleRateOverride,
                    out error))
            {
                return false;
            }

            AudioSampleRateSetting setting =
                (AudioSampleRateSetting)sampleRateSetting.integerValue;
            if (!TryValidateAudioSampleRateCombination(
                    setting,
                    (uint)sampleRateOverride.integerValue,
                    out error))
            {
                return false;
            }

            try
            {
                return TryApplySampleRatePair(
                    audioImporter,
                    scope,
                    platform,
                    setting,
                    (uint)sampleRateOverride.integerValue,
                    out error);
            }
            catch (Exception exception)
            {
                error = "Could not write audio sample-rate settings: " +
                        exception.Message;
                return false;
            }
        }

        private static bool TryValidateSampleRateRequest(
            AssetImporter importer,
            OptimizationModels.ImporterSettingScope scope,
            PlatformState platform,
            ValueState sampleRateSetting,
            ValueState sampleRateOverride,
            out string error)
        {
            return TryValidatePropertyRequest(
                    importer,
                    OptimizationModels.ImporterProperty
                        .AudioSampleRateSetting,
                    scope,
                    platform,
                    out error) &&
                TryValidatePropertyRequest(
                    importer,
                    OptimizationModels.ImporterProperty
                        .AudioSampleRateOverride,
                    scope,
                    platform,
                    out error) &&
                TryValidateValue(
                    OptimizationModels.ImporterProperty
                        .AudioSampleRateSetting,
                    sampleRateSetting,
                    out error) &&
                TryValidateValue(
                    OptimizationModels.ImporterProperty
                        .AudioSampleRateOverride,
                    sampleRateOverride,
                    out error);
        }

        private static bool TryApplySampleRatePair(
            AudioImporter audioImporter,
            OptimizationModels.ImporterSettingScope scope,
            PlatformState platform,
            AudioSampleRateSetting setting,
            uint sampleRateOverride,
            out string error)
        {
            error = string.Empty;
            BuildTargetGroup group =
                (BuildTargetGroup)platform.buildTargetGroup;
            bool isOverride = scope ==
                OptimizationModels.ImporterSettingScope.PlatformOverride;
            AudioImporterSampleSettings settings;
            if (isOverride)
            {
                if (!audioImporter.ContainsSampleSettingsOverride(group))
                {
                    error = "The captured audio platform override no " +
                            "longer exists.";
                    return false;
                }

                settings = audioImporter.GetOverrideSampleSettings(group);
            }
            else
            {
                settings = audioImporter.defaultSampleSettings;
            }

            settings.sampleRateSetting = setting;
            settings.sampleRateOverride = sampleRateOverride;
            if (isOverride)
            {
                if (!audioImporter.SetOverrideSampleSettings(
                        group,
                        settings))
                {
                    error = "Unity rejected the audio platform override " +
                            "settings.";
                    return false;
                }
            }
            else
            {
                audioImporter.defaultSampleSettings = settings;
            }

            return true;
        }

        private static bool TryWriteAudioProperty(
            AudioImporter importer,
            OptimizationModels.ImporterProperty property,
            OptimizationModels.ImporterSettingScope scope,
            PlatformState platform,
            ValueState value,
            out string error)
        {
            error = string.Empty;
            switch (property)
            {
                case OptimizationModels.ImporterProperty.AudioForceToMono:
                    importer.forceToMono = value.booleanValue;
                    return true;
                case OptimizationModels.ImporterProperty.AudioLoadInBackground:
                    importer.loadInBackground = value.booleanValue;
                    return true;
            }

            var group = (BuildTargetGroup)platform.buildTargetGroup;
            bool isOverride = scope == OptimizationModels.ImporterSettingScope.PlatformOverride;

            if (isOverride && !importer.ContainsSampleSettingsOverride(group))
            {
                error = "The captured audio platform override no longer exists.";
                return false;
            }

            AudioImporterSampleSettings settings = isOverride
                ? importer.GetOverrideSampleSettings(group)
                : importer.defaultSampleSettings;

            if (!TryApplyAudioValue(ref settings, property, value))
            {
                error = $"Property {property} does not belong to an audio importer.";
                return false;
            }

            if (!TryValidateAudioSampleRateCombination(
                    settings.sampleRateSetting,
                    settings.sampleRateOverride,
                    out error))
            {
                return false;
            }

            if (!isOverride)
            {
                importer.defaultSampleSettings = settings;
                return true;
            }

            if (!importer.SetOverrideSampleSettings(group, settings))
            {
                error = "Unity rejected the audio platform override settings.";
                return false;
            }

            return true;
        }

        private static bool TryApplyAudioValue(
            ref AudioImporterSampleSettings settings,
            OptimizationModels.ImporterProperty property,
            ValueState value)
        {
            switch (property)
            {
                case OptimizationModels.ImporterProperty.AudioLoadType:
                    settings.loadType = (AudioClipLoadType)value.integerValue;
                    return true;
                case OptimizationModels.ImporterProperty.AudioCompressionFormat:
                    settings.compressionFormat = (AudioCompressionFormat)value.integerValue;
                    return true;
                case OptimizationModels.ImporterProperty.AudioQuality:
                    settings.quality = value.floatValue;
                    return true;
                case OptimizationModels.ImporterProperty.AudioSampleRateSetting:
                    settings.sampleRateSetting = (AudioSampleRateSetting)value.integerValue;
                    return true;
                case OptimizationModels.ImporterProperty.AudioSampleRateOverride:
                    settings.sampleRateOverride = (uint)value.integerValue;
                    return true;
                case OptimizationModels.ImporterProperty.AudioPreload:
                    settings.preloadAudioData = value.booleanValue;
                    return true;
                default:
                    return false;
            }
        }
    }
}
