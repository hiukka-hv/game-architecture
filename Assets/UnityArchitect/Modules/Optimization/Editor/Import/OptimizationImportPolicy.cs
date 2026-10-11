using System;
using System.Collections.Generic;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal static class OptimizationImportPolicy
    {
        internal static IReadOnlyList<OptimizationModels.OptimizationFinding> Evaluate(
            OptimizationAssetSnapshot.AssetRecord r, OptimizationModels.OptimizationProfile p)
        {
            if (r == null || p == null)
            {
                throw new ArgumentNullException(r == null ? nameof(r) : nameof(p));
            }
            List<OptimizationModels.OptimizationFinding> findings =
                new List<OptimizationModels.OptimizationFinding>();
            if (r.AssetKind == OptimizationModels.AssetKind.Texture &&
                p.Manages(OptimizationModels.ManagedImportFields.TextureMaxSize))
            {
                Add(findings, r, p, OptimizationModels.ImporterProperty.TextureMaxSize,
                    OptimizationModels.OptimizationPropertyValue.FromInteger(r.MaxTextureSize),
                    OptimizationModels.OptimizationPropertyValue.FromInteger(p.MaxTextureSize));
            }
            if (r.AssetKind == OptimizationModels.AssetKind.Texture &&
                p.Manages(OptimizationModels.ManagedImportFields.TextureCompression))
            {
                Add(findings, r, p, OptimizationModels.ImporterProperty.TextureCompression,
                    OptimizationModels.OptimizationPropertyValue.FromInteger((int)r.TextureCompression),
                    OptimizationModels.OptimizationPropertyValue.FromInteger((int)p.TextureCompression));
            }
            if (r.AssetKind == OptimizationModels.AssetKind.Texture &&
                p.Manages(OptimizationModels.ManagedImportFields.TextureCompressionQuality))
            {
                Add(findings, r, p, OptimizationModels.ImporterProperty.TextureCompressionQuality,
                    OptimizationModels.OptimizationPropertyValue.FromInteger(r.TextureCompressionQuality),
                    OptimizationModels.OptimizationPropertyValue.FromInteger(p.TextureCompressionQuality));
            }
            if (r.AssetKind == OptimizationModels.AssetKind.Texture &&
                p.Manages(OptimizationModels.ManagedImportFields.TextureReadable))
            {
                Add(findings, r, p, OptimizationModels.ImporterProperty.TextureReadable,
                    OptimizationModels.OptimizationPropertyValue.FromBoolean(r.IsReadable),
                    OptimizationModels.OptimizationPropertyValue.FromBoolean(p.TextureReadable));
            }
            if (r.AssetKind == OptimizationModels.AssetKind.Audio &&
                p.Manages(OptimizationModels.ManagedImportFields.AudioLoadType))
            {
                Add(findings, r, p, OptimizationModels.ImporterProperty.AudioLoadType,
                    OptimizationModels.OptimizationPropertyValue.FromInteger((int)r.AudioLoadType),
                    OptimizationModels.OptimizationPropertyValue.FromInteger((int)p.AudioLoadType));
            }
            if (r.AssetKind == OptimizationModels.AssetKind.Audio &&
                p.Manages(OptimizationModels.ManagedImportFields.AudioCompressionFormat))
            {
                Add(findings, r, p, OptimizationModels.ImporterProperty.AudioCompressionFormat,
                    OptimizationModels.OptimizationPropertyValue.FromInteger((int)r.AudioCompressionFormat),
                    OptimizationModels.OptimizationPropertyValue.FromInteger((int)p.AudioCompressionFormat));
            }
            if (r.AssetKind == OptimizationModels.AssetKind.Audio &&
                p.Manages(OptimizationModels.ManagedImportFields.AudioQuality))
            {
                Add(findings, r, p, OptimizationModels.ImporterProperty.AudioQuality,
                    OptimizationModels.OptimizationPropertyValue.FromFloat(r.AudioQuality),
                    OptimizationModels.OptimizationPropertyValue.FromFloat(p.AudioQuality));
            }
            if (r.AssetKind == OptimizationModels.AssetKind.Audio &&
                p.Manages(OptimizationModels.ManagedImportFields.AudioSampleRate))
            {
                Add(findings, r, p, OptimizationModels.ImporterProperty.AudioSampleRateSetting,
                    OptimizationModels.OptimizationPropertyValue.FromInteger((int)r.AudioSampleRateSetting),
                    OptimizationModels.OptimizationPropertyValue.FromInteger((int)p.AudioSampleRateSetting));
            }
            if (r.AssetKind == OptimizationModels.AssetKind.Audio &&
                p.Manages(OptimizationModels.ManagedImportFields.AudioSampleRate) &&
                p.AudioSampleRateSetting == AudioSampleRateSetting.OverrideSampleRate)
            {
                Add(findings, r, p, OptimizationModels.ImporterProperty.AudioSampleRateOverride,
                    OptimizationModels.OptimizationPropertyValue.FromInteger(r.AudioSampleRateOverride),
                    OptimizationModels.OptimizationPropertyValue.FromInteger(p.AudioSampleRateOverride));
            }
            return findings.AsReadOnly();
        }

        private static void Add(List<OptimizationModels.OptimizationFinding> findings,
            OptimizationAssetSnapshot.AssetRecord record, OptimizationModels.OptimizationProfile profile,
            OptimizationModels.ImporterProperty property,
            OptimizationModels.OptimizationPropertyValue before,
            OptimizationModels.OptimizationPropertyValue after)
        {
            if (before.Equals(after))
            {
                return;
            }
            findings.Add(new OptimizationModels.OptimizationFinding(
                "import.policy." + property, record.AssetPath, record.AssetKind,
                OptimizationModels.FindingSeverity.Information,
                OptimizationModels.ChangeSafety.ReviewRequired,
                OptimizationModels.EvidenceKind.Calculated,
                "Import policy: " + property,
                record.PolicySource + " Resolved profile: " + profile.DisplayName + " (" + profile.Id + "). " +
                "Default settings only. Existing platform overrides are preserved. " +
                "Review quality and rebuild to measure the result.",
                0L, 0L, new OptimizationModels.OptimizationChangeProposal(
                    property, OptimizationModels.ImporterSettingScope.Default, before, after)));
        }

        internal static void Apply(AssetImporter importer, OptimizationModels.OptimizationProfile profile)
        {
            if (importer == null || profile == null)
            {
                throw new ArgumentNullException(importer == null ? nameof(importer) : nameof(profile));
            }
            if (!profile.TryValidate(out string error))
            {
                throw new ArgumentException(error, nameof(profile));
            }
            TextureImporter t = importer as TextureImporter;
            AudioImporter audio = importer as AudioImporter;
            if (t == null && audio == null)
            {
                throw new ArgumentException("Unsupported importer.", nameof(importer));
            }
            AudioImporterSampleSettings a = audio == null ? default : audio.defaultSampleSettings;
            OptimizationAssetSnapshot.AssetRecord record = new OptimizationAssetSnapshot.AssetRecord(
                importer.assetPath, string.Empty, t == null ? OptimizationModels.AssetKind.Audio :
                    OptimizationModels.AssetKind.Texture, 0L);
            if (t != null)
            {
                record.MaxTextureSize = t.maxTextureSize;
                record.TextureCompression = t.textureCompression;
                record.TextureCompressionQuality = t.compressionQuality;
                record.IsReadable = t.isReadable;
            }
            else
            {
                record.AudioLoadType = a.loadType;
                record.AudioCompressionFormat = a.compressionFormat;
                record.AudioQuality = a.quality;
                record.AudioSampleRateSetting = a.sampleRateSetting;
                record.AudioSampleRateOverride = (int)Math.Min(a.sampleRateOverride, int.MaxValue);
            }
            IReadOnlyList<OptimizationModels.OptimizationFinding> changes = Evaluate(record, profile);
            foreach (OptimizationModels.OptimizationFinding finding in changes)
            {
                OptimizationModels.OptimizationPropertyValue value = finding.Proposal.DesiredValue;
                switch (finding.Proposal.Property)
                {
                    case OptimizationModels.ImporterProperty.TextureMaxSize:
                        t.maxTextureSize = value.IntegerValue;
                        break;
                    case OptimizationModels.ImporterProperty.TextureCompression:
                        t.textureCompression = (TextureImporterCompression)value.IntegerValue;
                        break;
                    case OptimizationModels.ImporterProperty.TextureCompressionQuality:
                        t.compressionQuality = value.IntegerValue;
                        break;
                    case OptimizationModels.ImporterProperty.TextureReadable:
                        t.isReadable = value.BooleanValue;
                        break;
                    case OptimizationModels.ImporterProperty.AudioLoadType:
                        a.loadType = (UnityEngine.AudioClipLoadType)value.IntegerValue;
                        break;
                    case OptimizationModels.ImporterProperty.AudioCompressionFormat:
                        a.compressionFormat = (UnityEngine.AudioCompressionFormat)value.IntegerValue;
                        break;
                    case OptimizationModels.ImporterProperty.AudioQuality:
                        a.quality = value.FloatValue;
                        break;
                    case OptimizationModels.ImporterProperty.AudioSampleRateSetting:
                        a.sampleRateSetting = (AudioSampleRateSetting)value.IntegerValue;
                        break;
                    case OptimizationModels.ImporterProperty.AudioSampleRateOverride:
                        a.sampleRateOverride = (uint)value.IntegerValue;
                        break;
                    default:
                        throw new InvalidOperationException("Unsupported policy property.");
                }
            }
            if (audio != null && changes.Count > 0)
            {
                audio.defaultSampleSettings = a;
            }
        }
    }
}
