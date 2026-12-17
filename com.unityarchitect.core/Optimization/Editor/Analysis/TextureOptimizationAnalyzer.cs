using System.Collections.Generic;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed class TextureOptimizationAnalyzer
    {
        internal void AnalyzeObservations(
            OptimizationAssetSnapshot.AssetRecord record,
            List<OptimizationModels.OptimizationFinding> findings)
        {
            if (record == null || findings == null ||
                record.AssetKind != OptimizationModels.AssetKind.Texture)
            {
                return;
            }

            if (record.SpriteImportMode == SpriteImportMode.Multiple && record.SpriteCount <= 1)
            {
                findings.Add(new OptimizationModels.OptimizationFinding(
                    "texture.sprite-multiple-single", record.AssetPath, record.AssetKind,
                    OptimizationModels.FindingSeverity.Information,
                    OptimizationModels.ChangeSafety.ManualAction,
                    OptimizationModels.EvidenceKind.Calculated,
                    "Sprite Mode Multiple holds one sprite",
                    "Switch to Single to drop the sliced sub-asset. Scenes, prefabs and animations that reference " +
                    "the sliced sprite must be relinked to the new one.",
                    0L, 0L));
            }

            if (record.IsReadable)
            {
                findings.Add(new OptimizationModels.OptimizationFinding(
                    "texture.read-write", record.AssetPath, record.AssetKind,
                    OptimizationModels.FindingSeverity.Information,
                    OptimizationModels.ChangeSafety.ManualAction,
                    OptimizationModels.EvidenceKind.Calculated,
                    "Read/Write keeps a CPU copy",
                    "Review scripts that read texture pixels before disabling Read/Write. " +
                    "Profile compliance alone does not remove this memory cost.",
                    0L, 0L));
            }

            if (record.TextureCompression == TextureImporterCompression.Uncompressed)
            {
                findings.Add(new OptimizationModels.OptimizationFinding(
                    "texture.uncompressed", record.AssetPath, record.AssetKind,
                    OptimizationModels.FindingSeverity.Information,
                    OptimizationModels.ChangeSafety.ManualAction,
                    OptimizationModels.EvidenceKind.Calculated,
                    "Texture defaults disable compression",
                    "Review alpha, visual quality and target GPU support before choosing compression. Platform overrides may differ.",
                    0L, 0L));
            }

        }

        public void Analyze(
            OptimizationAssetSnapshot.AssetRecord record,
            OptimizationModels.OptimizationProfile profile,
            List<OptimizationModels.OptimizationFinding> findings)
        {
            Analyze(record, profile, null, findings);
        }

        public void Analyze(
            OptimizationAssetSnapshot.AssetRecord record,
            OptimizationModels.OptimizationProfile profile,
            OptimizationModels.PlatformDescriptor platform,
            List<OptimizationModels.OptimizationFinding> findings)
        {
            if (record == null || profile == null || findings == null ||
                record.AssetKind != OptimizationModels.AssetKind.Texture)
            {
                return;
            }

            long currentBytes = TextureSizeEstimator.EstimateImportedBytes(record);
            long targetBytes = TextureSizeEstimator.EstimateWithMaxSize(record, profile.MaxTextureSize);

            AddReadWrite(record, currentBytes, findings);
            AddMaxSize(record, profile, currentBytes, targetBytes, findings);
            AddCompression(record, profile, findings);
            AddCompressionQuality(record, profile, currentBytes, findings);
            AddFormat(record, profile, platform, currentBytes, findings);
        }

        private static void AddReadWrite(
            OptimizationAssetSnapshot.AssetRecord record,
            long currentBytes,
            List<OptimizationModels.OptimizationFinding> findings)
        {
            if (!record.IsReadable)
            {
                return;
            }

            findings.Add(
                new OptimizationModels.OptimizationFinding(
                    "texture.read-write",
                    record.AssetPath,
                    record.AssetKind,
                    OptimizationModels.FindingSeverity.Warning,
                    OptimizationModels.ChangeSafety.ReviewRequired,
                    OptimizationModels.EvidenceKind.Estimated,
                    "Read/Write keeps an additional CPU copy",
                    "Disable only after verifying no script requires pixel or native texture data.",
                    currentBytes * 2L,
                    currentBytes,
                    new OptimizationModels.OptimizationChangeProposal(
                        OptimizationModels.ImporterProperty.TextureReadable,
                        OptimizationModels.ImporterSettingScope.Default,
                        OptimizationModels.OptimizationPropertyValue.FromBoolean(true),
                        OptimizationModels.OptimizationPropertyValue.FromBoolean(false))));
        }

        private static void AddMaxSize(
            OptimizationAssetSnapshot.AssetRecord record,
            OptimizationModels.OptimizationProfile profile,
            long currentBytes,
            long targetBytes,
            List<OptimizationModels.OptimizationFinding> findings)
        {
            if (record.MaxTextureSize <= profile.MaxTextureSize ||
                (record.Width <= profile.MaxTextureSize && record.Height <= profile.MaxTextureSize))
            {
                return;
            }

            findings.Add(
                new OptimizationModels.OptimizationFinding(
                    "texture.max-size",
                    record.AssetPath,
                    record.AssetKind,
                    OptimizationModels.FindingSeverity.Warning,
                    OptimizationModels.ChangeSafety.ReviewRequired,
                    OptimizationModels.EvidenceKind.Estimated,
                    "Texture exceeds profile maximum",
                    $"Importer maximum is {record.MaxTextureSize}; profile maximum is {profile.MaxTextureSize}.",
                    currentBytes,
                    targetBytes,
                    new OptimizationModels.OptimizationChangeProposal(
                        OptimizationModels.ImporterProperty.TextureMaxSize,
                        record.SettingScope,
                        OptimizationModels.OptimizationPropertyValue.FromInteger(record.MaxTextureSize),
                        OptimizationModels.OptimizationPropertyValue.FromInteger(profile.MaxTextureSize))));
        }

        private static void AddCompression(
            OptimizationAssetSnapshot.AssetRecord record,
            OptimizationModels.OptimizationProfile profile,
            List<OptimizationModels.OptimizationFinding> findings)
        {
            if (record.TextureCompression != TextureImporterCompression.Uncompressed ||
                profile.TextureCompression == record.TextureCompression)
            {
                return;
            }

            findings.Add(
                new OptimizationModels.OptimizationFinding(
                    "texture.compression",
                    record.AssetPath,
                    record.AssetKind,
                    OptimizationModels.FindingSeverity.Warning,
                    OptimizationModels.ChangeSafety.ReviewRequired,
                    OptimizationModels.EvidenceKind.Estimated,
                    "Texture compression is disabled",
                    "The selected profile uses Unity target compression. " +
                    "Reimport and rebuild to measure size; inspect visual artifacts on devices.",
                    0L,
                    0L,
                    new OptimizationModels.OptimizationChangeProposal(
                        OptimizationModels.ImporterProperty.TextureCompression,
                        record.SettingScope,
                        OptimizationModels.OptimizationPropertyValue.FromInteger((int)record.TextureCompression),
                        OptimizationModels.OptimizationPropertyValue.FromInteger((int)profile.TextureCompression))));
        }

        private static void AddCompressionQuality(
            OptimizationAssetSnapshot.AssetRecord record,
            OptimizationModels.OptimizationProfile profile,
            long currentBytes,
            List<OptimizationModels.OptimizationFinding> findings)
        {
            if (record.TextureCompressionQuality <= profile.TextureCompressionQuality)
            {
                return;
            }

            findings.Add(
                new OptimizationModels.OptimizationFinding(
                    "texture.compression-quality",
                    record.AssetPath,
                    record.AssetKind,
                    OptimizationModels.FindingSeverity.Information,
                    OptimizationModels.ChangeSafety.ReviewRequired,
                    OptimizationModels.EvidenceKind.Estimated,
                    "Texture compression quality exceeds profile",
                    $"Current quality is {record.TextureCompressionQuality}; " +
                    $"profile quality is {profile.TextureCompressionQuality}. " +
                    "Review artifacts on representative devices.",
                    currentBytes,
                    currentBytes,
                    new OptimizationModels.OptimizationChangeProposal(
                        OptimizationModels.ImporterProperty.TextureCompressionQuality,
                        record.SettingScope,
                        OptimizationModels.OptimizationPropertyValue.FromInteger(record.TextureCompressionQuality),
                        OptimizationModels.OptimizationPropertyValue.FromInteger(
                            profile.TextureCompressionQuality))));
        }

        private static void AddFormat(
            OptimizationAssetSnapshot.AssetRecord record,
            OptimizationModels.OptimizationProfile profile,
            OptimizationModels.PlatformDescriptor platform,
            long currentBytes,
            List<OptimizationModels.OptimizationFinding> findings)
        {
            if (profile.TextureFormat == TextureImporterFormat.Automatic)
            {
                return;
            }

            if (record.SettingScope == OptimizationModels.ImporterSettingScope.Default)
            {
                findings.Add(
                    new OptimizationModels.OptimizationFinding(
                        "texture.platform-format.requires-override",
                        record.AssetPath,
                        record.AssetKind,
                        OptimizationModels.FindingSeverity.Information,
                        OptimizationModels.ChangeSafety.ManualAction,
                        OptimizationModels.EvidenceKind.Calculated,
                        "Concrete texture format needs a target override",
                        "This importer uses shared default settings. Create and review a target-specific " +
                        "importer override before using a concrete profile format.",
                        currentBytes,
                        currentBytes));
                return;
            }

            if (record.TextureFormat == profile.TextureFormat)
            {
                return;
            }

            findings.Add(IsProfileFormatValid(record, profile, platform)
                ? CreateFormatDiffersFinding(record, profile, currentBytes)
                : CreateFormatUnsupportedFinding(record, currentBytes));
        }

        private static OptimizationModels.OptimizationFinding CreateFormatDiffersFinding(
            OptimizationAssetSnapshot.AssetRecord record,
            OptimizationModels.OptimizationProfile profile,
            long currentBytes)
        {
            return new OptimizationModels.OptimizationFinding(
                "texture.platform-format",
                record.AssetPath,
                record.AssetKind,
                OptimizationModels.FindingSeverity.Warning,
                OptimizationModels.ChangeSafety.ReviewRequired,
                OptimizationModels.EvidenceKind.Calculated,
                "Target texture format differs from profile",
                $"Active target format is {record.TextureFormat}; profile format is " +
                $"{profile.TextureFormat}. Review target GPU support and visual output before applying.",
                currentBytes,
                currentBytes,
                new OptimizationModels.OptimizationChangeProposal(
                    OptimizationModels.ImporterProperty.TextureFormat,
                    record.SettingScope,
                    OptimizationModels.OptimizationPropertyValue.FromInteger((int)record.TextureFormat),
                    OptimizationModels.OptimizationPropertyValue.FromInteger((int)profile.TextureFormat)));
        }

        private static OptimizationModels.OptimizationFinding CreateFormatUnsupportedFinding(
            OptimizationAssetSnapshot.AssetRecord record,
            long currentBytes)
        {
            return new OptimizationModels.OptimizationFinding(
                "texture.platform-format.unsupported",
                record.AssetPath,
                record.AssetKind,
                OptimizationModels.FindingSeverity.Information,
                OptimizationModels.ChangeSafety.ManualAction,
                OptimizationModels.EvidenceKind.Calculated,
                "Profile texture format is unavailable for this target",
                "Unity does not support the profile's concrete texture format for the captured target and " +
                "texture type. Choose a compatible target override manually.",
                currentBytes,
                currentBytes);
        }

        private static bool IsProfileFormatValid(
            OptimizationAssetSnapshot.AssetRecord record,
            OptimizationModels.OptimizationProfile profile,
            OptimizationModels.PlatformDescriptor platform)
        {
            return platform == null ||
                   TextureImporter.IsPlatformTextureFormatValid(
                       record.TextureType,
                       platform.Target,
                       profile.TextureFormat);
        }
    }
}
