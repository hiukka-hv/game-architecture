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
            if (r.AssetKind == OptimizationModels.AssetKind.Texture)
            {
                EvaluateTexture(findings, r, p);
            }
            else if (r.AssetKind == OptimizationModels.AssetKind.Audio)
            {
                EvaluateAudio(findings, r, p);
            }
            return findings.AsReadOnly();
        }

        private static void EvaluateTexture(List<OptimizationModels.OptimizationFinding> findings,
            OptimizationAssetSnapshot.AssetRecord r, OptimizationModels.OptimizationProfile p)
        {
            if (p.Manages(OptimizationModels.ManagedImportFields.TextureMaxSize))
            {
                Add(findings, r, p, OptimizationModels.ImporterProperty.TextureMaxSize,
                    OptimizationModels.OptimizationPropertyValue.FromInteger(r.MaxTextureSize),
                    OptimizationModels.OptimizationPropertyValue.FromInteger(p.MaxTextureSize));
            }
            if (p.Manages(OptimizationModels.ManagedImportFields.TextureCompression))
            {
                Add(findings, r, p, OptimizationModels.ImporterProperty.TextureCompression,
                    OptimizationModels.OptimizationPropertyValue.FromInteger((int)r.TextureCompression),
                    OptimizationModels.OptimizationPropertyValue.FromInteger((int)p.TextureCompression));
            }
            if (p.Manages(OptimizationModels.ManagedImportFields.TextureCompressionQuality))
            {
                Add(findings, r, p, OptimizationModels.ImporterProperty.TextureCompressionQuality,
                    OptimizationModels.OptimizationPropertyValue.FromInteger(r.TextureCompressionQuality),
                    OptimizationModels.OptimizationPropertyValue.FromInteger(p.TextureCompressionQuality));
            }
            if (p.Manages(OptimizationModels.ManagedImportFields.TextureReadable))
            {
                Add(findings, r, p, OptimizationModels.ImporterProperty.TextureReadable,
                    OptimizationModels.OptimizationPropertyValue.FromBoolean(r.IsReadable),
                    OptimizationModels.OptimizationPropertyValue.FromBoolean(p.TextureReadable));
            }
            if (p.Manages(OptimizationModels.ManagedImportFields.TexturePlatformOverrides))
            {
                EvaluateNamedOverrides(findings, r, p);
            }
        }

        private static void EvaluateNamedOverrides(List<OptimizationModels.OptimizationFinding> findings,
            OptimizationAssetSnapshot.AssetRecord r, OptimizationModels.OptimizationProfile p)
        {
            foreach (OptimizationModels.TexturePlatformOverride entry in p.TextureOverrides)
            {
                if (!r.NamedTextureOverrides.TryGetValue(entry.PlatformName,
                        out OptimizationAssetSnapshot.TextureOverrideState state))
                {
                    continue;
                }
                string platform = entry.PlatformName;
                OptimizationModels.TextureFormatRule rule = entry.Resolve(r.SourceFacts,
                    out TextureImporterFormat format, out int maxSize);
                string because = rule == null ? "Row default. " : "Rule: " + rule.Describe() + ". ";
                if (!r.SourceFacts.IsSourceKnown)
                {
                    because += "Source size and alpha were unavailable, so alpha was assumed; reimport and analyze again. ";
                }
                Add(findings, r, p, OptimizationModels.ImporterProperty.TextureOverrideEnabled,
                    OptimizationModels.OptimizationPropertyValue.FromBoolean(state.IsOverridden),
                    OptimizationModels.OptimizationPropertyValue.FromBoolean(true), platform);
                Add(findings, r, p, OptimizationModels.ImporterProperty.TextureMaxSize,
                    OptimizationModels.OptimizationPropertyValue.FromInteger(state.MaxTextureSize),
                    OptimizationModels.OptimizationPropertyValue.FromInteger(maxSize), platform, because);
                Add(findings, r, p, OptimizationModels.ImporterProperty.TextureFormat,
                    OptimizationModels.OptimizationPropertyValue.FromInteger((int)state.Format),
                    OptimizationModels.OptimizationPropertyValue.FromInteger((int)format), platform, because);
                Add(findings, r, p, OptimizationModels.ImporterProperty.TextureCompressionQuality,
                    OptimizationModels.OptimizationPropertyValue.FromInteger(state.CompressionQuality),
                    OptimizationModels.OptimizationPropertyValue.FromInteger(entry.CompressionQuality), platform);
            }
        }

        /// <summary>Records the texture settings of every known importer platform for named-override policy.</summary>
        internal static void CaptureNamedOverrides(OptimizationAssetSnapshot.AssetRecord record, TextureImporter importer)
        {
            record.SourceFacts = OptimizationModels.TextureFacts.From(importer);
            foreach (string platformName in OptimizationPlatformResolver.GetKnownImporterPlatformNames())
            {
                TextureImporterPlatformSettings settings = importer.GetPlatformTextureSettings(platformName);
                if (settings != null)
                {
                    record.NamedTextureOverrides[platformName] = new OptimizationAssetSnapshot.TextureOverrideState(settings);
                }
            }
        }

        private static void EvaluateAudio(List<OptimizationModels.OptimizationFinding> findings,
            OptimizationAssetSnapshot.AssetRecord r, OptimizationModels.OptimizationProfile p)
        {
            if (p.Manages(OptimizationModels.ManagedImportFields.AudioLoadType))
            {
                Add(findings, r, p, OptimizationModels.ImporterProperty.AudioLoadType,
                    OptimizationModels.OptimizationPropertyValue.FromInteger((int)r.AudioLoadType),
                    OptimizationModels.OptimizationPropertyValue.FromInteger((int)p.AudioLoadType));
            }
            if (p.Manages(OptimizationModels.ManagedImportFields.AudioCompressionFormat))
            {
                Add(findings, r, p, OptimizationModels.ImporterProperty.AudioCompressionFormat,
                    OptimizationModels.OptimizationPropertyValue.FromInteger((int)r.AudioCompressionFormat),
                    OptimizationModels.OptimizationPropertyValue.FromInteger((int)p.AudioCompressionFormat));
            }
            if (p.Manages(OptimizationModels.ManagedImportFields.AudioQuality))
            {
                Add(findings, r, p, OptimizationModels.ImporterProperty.AudioQuality,
                    OptimizationModels.OptimizationPropertyValue.FromFloat(r.AudioQuality),
                    OptimizationModels.OptimizationPropertyValue.FromFloat(p.AudioQuality));
            }
            EvaluateAudioFlags(findings, r, p);
            if (!p.Manages(OptimizationModels.ManagedImportFields.AudioSampleRate))
            {
                return;
            }
            Add(findings, r, p, OptimizationModels.ImporterProperty.AudioSampleRateSetting,
                OptimizationModels.OptimizationPropertyValue.FromInteger((int)r.AudioSampleRateSetting),
                OptimizationModels.OptimizationPropertyValue.FromInteger((int)p.AudioSampleRateSetting));
            if (p.AudioSampleRateSetting == AudioSampleRateSetting.OverrideSampleRate)
            {
                Add(findings, r, p, OptimizationModels.ImporterProperty.AudioSampleRateOverride,
                    OptimizationModels.OptimizationPropertyValue.FromInteger(r.AudioSampleRateOverride),
                    OptimizationModels.OptimizationPropertyValue.FromInteger(p.AudioSampleRateOverride));
            }
        }

        private static void EvaluateAudioFlags(List<OptimizationModels.OptimizationFinding> findings,
            OptimizationAssetSnapshot.AssetRecord r, OptimizationModels.OptimizationProfile p)
        {
            if (p.Manages(OptimizationModels.ManagedImportFields.AudioForceToMono))
            {
                Add(findings, r, p, OptimizationModels.ImporterProperty.AudioForceToMono,
                    OptimizationModels.OptimizationPropertyValue.FromBoolean(r.AudioForceToMono),
                    OptimizationModels.OptimizationPropertyValue.FromBoolean(p.AudioForceToMono));
            }
            if (p.Manages(OptimizationModels.ManagedImportFields.AudioPreload))
            {
                Add(findings, r, p, OptimizationModels.ImporterProperty.AudioPreload,
                    OptimizationModels.OptimizationPropertyValue.FromBoolean(r.AudioPreload),
                    OptimizationModels.OptimizationPropertyValue.FromBoolean(p.AudioPreload));
            }
            if (p.Manages(OptimizationModels.ManagedImportFields.AudioLoadInBackground))
            {
                Add(findings, r, p, OptimizationModels.ImporterProperty.AudioLoadInBackground,
                    OptimizationModels.OptimizationPropertyValue.FromBoolean(r.AudioLoadInBackground),
                    OptimizationModels.OptimizationPropertyValue.FromBoolean(p.AudioLoadInBackground));
            }
        }

        private static void Add(List<OptimizationModels.OptimizationFinding> findings,
            OptimizationAssetSnapshot.AssetRecord record, OptimizationModels.OptimizationProfile profile,
            OptimizationModels.ImporterProperty property,
            OptimizationModels.OptimizationPropertyValue before,
            OptimizationModels.OptimizationPropertyValue after,
            string platformName = "",
            string because = "")
        {
            if (before.Equals(after))
            {
                return;
            }
            bool named = platformName.Length > 0;
            string scopeNote = named
                ? platformName + " platform override; created when missing. "
                : "Default settings only. Existing platform overrides are preserved. ";
            findings.Add(new OptimizationModels.OptimizationFinding(
                named ? "import.policy." + platformName + "." + property : "import.policy." + property,
                record.AssetPath, record.AssetKind,
                OptimizationModels.FindingSeverity.Information,
                OptimizationModels.ChangeSafety.ReviewRequired,
                OptimizationModels.EvidenceKind.Calculated,
                named ? "Import policy: " + platformName + " " + property : "Import policy: " + property,
                record.PolicySource + " Resolved profile: " + profile.DisplayName + " (" + profile.Id + "). " +
                scopeNote + because + "Review quality and rebuild to measure the result.",
                0L, 0L, new OptimizationModels.OptimizationChangeProposal(
                    property,
                    named ? OptimizationModels.ImporterSettingScope.NamedPlatformOverride
                        : OptimizationModels.ImporterSettingScope.Default,
                    before, after, platformName)));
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
            OptimizationAssetSnapshot.AssetRecord record = CaptureRecord(importer, t, a);
            IReadOnlyList<OptimizationModels.OptimizationFinding> changes = Evaluate(record, profile);
            foreach (OptimizationModels.OptimizationFinding finding in changes)
            {
                if (finding.Proposal.Scope == OptimizationModels.ImporterSettingScope.NamedPlatformOverride)
                {
                    continue;
                }
                OptimizationModels.OptimizationPropertyValue value = finding.Proposal.DesiredValue;
                if (!TryApplyTexture(t, finding.Proposal.Property, value) &&
                    !TryApplyAudio(ref a, finding.Proposal.Property, value) &&
                    !TryApplyAudioImporter(audio, finding.Proposal.Property, value))
                {
                    throw new InvalidOperationException("Unsupported policy property.");
                }
            }
            if (audio != null && changes.Count > 0)
            {
                audio.defaultSampleSettings = a;
            }
            if (t != null && profile.Manages(OptimizationModels.ManagedImportFields.TexturePlatformOverrides))
            {
                ApplyNamedOverrides(t, profile);
            }
            if (t != null && profile.Manages(OptimizationModels.ManagedImportFields.TextureSpriteMode))
            {
                ApplySpriteMode(t);
            }
        }

        // Only a first import: turning an existing sheet into one sprite would break every reference to its parts.
        private static void ApplySpriteMode(TextureImporter importer)
        {
            if (importer.importSettingsMissing && importer.textureType == TextureImporterType.Sprite &&
                importer.spriteImportMode == SpriteImportMode.Multiple)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
            }
        }

        private static bool TryApplyAudioImporter(AudioImporter importer, OptimizationModels.ImporterProperty property,
            OptimizationModels.OptimizationPropertyValue value)
        {
            if (importer == null)
            {
                return false;
            }
            switch (property)
            {
                case OptimizationModels.ImporterProperty.AudioForceToMono:
                    importer.forceToMono = value.BooleanValue;
                    return true;
                case OptimizationModels.ImporterProperty.AudioLoadInBackground:
                    importer.loadInBackground = value.BooleanValue;
                    return true;
                default:
                    return false;
            }
        }

        private static void ApplyNamedOverrides(TextureImporter importer, OptimizationModels.OptimizationProfile profile)
        {
            OptimizationModels.TextureFacts facts = OptimizationModels.TextureFacts.From(importer);
            foreach (OptimizationModels.TexturePlatformOverride entry in profile.TextureOverrides)
            {
                entry.Resolve(facts, out TextureImporterFormat format, out int maxSize);
                TextureImporterPlatformSettings settings = importer.GetPlatformTextureSettings(entry.PlatformName);
                settings.overridden = true;
                settings.maxTextureSize = maxSize;
                settings.format = format;
                settings.compressionQuality = entry.CompressionQuality;
                importer.SetPlatformTextureSettings(settings);
            }
        }

        private static OptimizationAssetSnapshot.AssetRecord CaptureRecord(
            AssetImporter importer, TextureImporter t, AudioImporterSampleSettings a)
        {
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
                record.AudioPreload = a.preloadAudioData;
                if (importer is AudioImporter audio)
                {
                    record.AudioForceToMono = audio.forceToMono;
                    record.AudioLoadInBackground = audio.loadInBackground;
                }
            }
            return record;
        }

        private static bool TryApplyTexture(TextureImporter t, OptimizationModels.ImporterProperty property,
            OptimizationModels.OptimizationPropertyValue value)
        {
            switch (property)
            {
                case OptimizationModels.ImporterProperty.TextureMaxSize:
                    t.maxTextureSize = value.IntegerValue;
                    return true;
                case OptimizationModels.ImporterProperty.TextureCompression:
                    t.textureCompression = (TextureImporterCompression)value.IntegerValue;
                    return true;
                case OptimizationModels.ImporterProperty.TextureCompressionQuality:
                    t.compressionQuality = value.IntegerValue;
                    return true;
                case OptimizationModels.ImporterProperty.TextureReadable:
                    t.isReadable = value.BooleanValue;
                    return true;
                default:
                    return false;
            }
        }

        private static bool TryApplyAudio(ref AudioImporterSampleSettings a,
            OptimizationModels.ImporterProperty property, OptimizationModels.OptimizationPropertyValue value)
        {
            switch (property)
            {
                case OptimizationModels.ImporterProperty.AudioLoadType:
                    a.loadType = (UnityEngine.AudioClipLoadType)value.IntegerValue;
                    return true;
                case OptimizationModels.ImporterProperty.AudioCompressionFormat:
                    a.compressionFormat = (UnityEngine.AudioCompressionFormat)value.IntegerValue;
                    return true;
                case OptimizationModels.ImporterProperty.AudioQuality:
                    a.quality = value.FloatValue;
                    return true;
                case OptimizationModels.ImporterProperty.AudioSampleRateSetting:
                    a.sampleRateSetting = (AudioSampleRateSetting)value.IntegerValue;
                    return true;
                case OptimizationModels.ImporterProperty.AudioSampleRateOverride:
                    a.sampleRateOverride = (uint)value.IntegerValue;
                    return true;
                case OptimizationModels.ImporterProperty.AudioPreload:
                    a.preloadAudioData = value.BooleanValue;
                    return true;
                default:
                    return false;
            }
        }
    }
}
