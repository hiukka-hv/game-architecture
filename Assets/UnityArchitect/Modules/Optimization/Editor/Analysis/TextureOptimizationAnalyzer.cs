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
                profile.TextureCompression !=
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
                    currentBytes));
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
                    OptimizationModels.ChangeSafety.Safe,
                    OptimizationModels.EvidenceKind.Estimated,
                    "Texture exceeds profile maximum",
                    $"Importer maximum is {record.MaxTextureSize}; profile " +
                    $"maximum is {profile.MaxTextureSize}.",
                    currentBytes,
                    targetBytes));
            }

            if (record.TextureCompression ==
                TextureImporterCompression.Uncompressed)
            {
                long compressedBytes =
                    TextureSizeEstimator.EstimateWithMaxSize(
                        record,
                        profile.MaxTextureSize,
                        true);
                findings.Add(new OptimizationModels.OptimizationFinding(
                    "texture.compression",
                    record.AssetPath,
                    record.AssetKind,
                    OptimizationModels.FindingSeverity.Warning,
                    OptimizationModels.ChangeSafety.Safe,
                    OptimizationModels.EvidenceKind.Estimated,
                    "Texture compression is disabled",
                    "The selected profile uses Unity target compression. " +
                    "Inspect visual artifacts on representative devices.",
                    currentBytes,
                    compressedBytes));
            }
        }
    }
}
