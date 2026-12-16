using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed partial class OptimizationImporterGateway
    {
        private static bool TryWriteTextureProperty(
            TextureImporter importer,
            OptimizationModels.ImporterProperty property,
            OptimizationModels.ImporterSettingScope scope,
            PlatformState platform,
            ValueState value,
            out string error)
        {
            error = string.Empty;

            if (scope == OptimizationModels.ImporterSettingScope.Default &&
                TryWriteTextureDefault(importer, property, value))
            {
                return true;
            }

            TextureImporterPlatformSettings settings = importer.GetPlatformTextureSettings(platform.importerPlatformName);
            if (scope == OptimizationModels.ImporterSettingScope.NamedPlatformOverride)
            {
                if (property == OptimizationModels.ImporterProperty.TextureOverrideEnabled)
                {
                    settings.overridden = value.booleanValue;
                }
                else if (!TryApplyTexturePlatformValue(settings, property, value))
                {
                    error = $"Property {property} has no texture platform override.";
                    return false;
                }

                importer.SetPlatformTextureSettings(settings);
                return true;
            }

            if (settings == null || !settings.overridden)
            {
                error = "The captured texture platform override no longer exists.";
                return false;
            }

            if (!TryApplyTexturePlatformValue(settings, property, value))
            {
                error = $"Property {property} has no texture platform override.";
                return false;
            }

            importer.SetPlatformTextureSettings(settings);
            return true;
        }

        /// <summary>Writes the importer-level texture setting for the property; false when it is not one.</summary>
        private static bool TryWriteTextureDefault(
            TextureImporter importer,
            OptimizationModels.ImporterProperty property,
            ValueState value)
        {
            switch (property)
            {
                case OptimizationModels.ImporterProperty.TextureReadable:
                    importer.isReadable = value.booleanValue;
                    return true;
                case OptimizationModels.ImporterProperty.TextureMaxSize:
                    importer.maxTextureSize = value.integerValue;
                    return true;
                case OptimizationModels.ImporterProperty.TextureCompression:
                    importer.textureCompression = (TextureImporterCompression)value.integerValue;
                    return true;
                case OptimizationModels.ImporterProperty.TextureCompressionQuality:
                    importer.compressionQuality = value.integerValue;
                    return true;
                default:
                    return false;
            }
        }

        private static bool TryApplyTexturePlatformValue(
            TextureImporterPlatformSettings settings,
            OptimizationModels.ImporterProperty property,
            ValueState value)
        {
            switch (property)
            {
                case OptimizationModels.ImporterProperty.TextureMaxSize:
                    settings.maxTextureSize = value.integerValue;
                    return true;
                case OptimizationModels.ImporterProperty.TextureCompression:
                    settings.textureCompression = (TextureImporterCompression)value.integerValue;
                    return true;
                case OptimizationModels.ImporterProperty.TextureCompressionQuality:
                    settings.compressionQuality = value.integerValue;
                    return true;
                case OptimizationModels.ImporterProperty.TextureFormat:
                    settings.format = (TextureImporterFormat)value.integerValue;
                    return true;
                default:
                    return false;
            }
        }
    }
}
