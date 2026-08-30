using System.Collections.Generic;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed class TextureOptimizationAnalyzer
    {
        public void Analyze(
            OptimizationAssetSnapshot.AssetRecord record,
            OptimizationModels.OptimizationProfile profile,
            List<OptimizationModels.OptimizationFinding> findings)
        {
            if (record == null || profile == null || findings == null ||
                record.AssetKind != OptimizationModels.AssetKind.Texture)
            {
                return;
            }

            long currentBytes = TextureSizeEstimator.EstimateImportedBytes(
                record.Width,
                record.Height,
                record.HasMipMaps,
                record.TextureCompression !=
                    TextureImporterCompression.Uncompressed);
            long targetBytes = TextureSizeEstimator.EstimateWithMaxSize(
                record,
                profile.MaxTextureSize,
                record.TextureCompression !=
                    TextureImporterCompression.Uncompressed);

            if (record.IsReadable)
            {
                findings.Add(new OptimizationModels.OptimizationFinding(
                    "texture.read-write",
                    record.AssetPath,
                    record.AssetKind,
                    OptimizationModels.FindingSeverity.Warning,
                    OptimizationModels.ChangeSafety.ReviewRequired,
                    OptimizationModels.EvidenceKind.Estimated,
                    "Read/Write keeps an additional CPU copy",
                    "Disable only after verifying no script requires pixel " +
                    "or native texture data.",
                    currentBytes * 2L,
                    currentBytes,
                    new OptimizationModels.OptimizationChangeProposal(
                        OptimizationModels.ImporterProperty.TextureReadable,
                        OptimizationModels.ImporterSettingScope.Default,
                        OptimizationModels.OptimizationPropertyValue
                            .FromBoolean(true),
                        OptimizationModels.OptimizationPropertyValue
                            .FromBoolean(false))));
            }

            if (record.MaxTextureSize > profile.MaxTextureSize &&
                (record.Width > profile.MaxTextureSize ||
                 record.Height > profile.MaxTextureSize))
            {
                findings.Add(new OptimizationModels.OptimizationFinding(
                    "texture.max-size",
                    record.AssetPath,
                    record.AssetKind,
                    OptimizationModels.FindingSeverity.Warning,
                    OptimizationModels.ChangeSafety.ReviewRequired,
                    OptimizationModels.EvidenceKind.Estimated,
                    "Texture exceeds profile maximum",
                    $"Importer maximum is {record.MaxTextureSize}; profile " +
                    $"maximum is {profile.MaxTextureSize}.",
                    currentBytes,
                    targetBytes,
                    new OptimizationModels.OptimizationChangeProposal(
                        OptimizationModels.ImporterProperty.TextureMaxSize,
                        record.SettingScope,
                        OptimizationModels.OptimizationPropertyValue
                            .FromInteger(record.MaxTextureSize),
                        OptimizationModels.OptimizationPropertyValue
                            .FromInteger(profile.MaxTextureSize))));
            }

            if (record.TextureCompression ==
                    TextureImporterCompression.Uncompressed &&
                profile.TextureCompression != record.TextureCompression)
            {
                long compressedBytes =
                    TextureSizeEstimator.EstimateWithMaxSize(
                        record,
                        record.MaxTextureSize,
                        true);
                findings.Add(new OptimizationModels.OptimizationFinding(
                    "texture.compression",
                    record.AssetPath,
                    record.AssetKind,
                    OptimizationModels.FindingSeverity.Warning,
                    OptimizationModels.ChangeSafety.ReviewRequired,
                    OptimizationModels.EvidenceKind.Estimated,
                    "Texture compression is disabled",
                    "The selected profile uses Unity target compression. " +
                    "Inspect visual artifacts on representative devices.",
                    currentBytes,
                    compressedBytes,
                    new OptimizationModels.OptimizationChangeProposal(
                        OptimizationModels.ImporterProperty
                            .TextureCompression,
                        record.SettingScope,
                        OptimizationModels.OptimizationPropertyValue
                            .FromInteger((int)record.TextureCompression),
                        OptimizationModels.OptimizationPropertyValue
                            .FromInteger((int)profile.TextureCompression))));
            }
        }
    }
}
