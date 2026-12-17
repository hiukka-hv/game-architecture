using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine.UIElements;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor.Tests
{
    public sealed partial class OptimizationApplyRestoreIntegrationTests
    {
        [Test]
        public void ApplyApproved_WhenOverrideHzAlreadyMatches_AppliesPolicyAndRestores()
        {
            OptimizationProjectConfig config = CreateActiveConfig();
            string path = _testRoot + "/Sample.wav";
            WriteWav(path, 1);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            AudioImporter importer = (AudioImporter)AssetImporter.GetAtPath(path);
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            settings.sampleRateOverride = 22050;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
            Assert.That(importer.defaultSampleSettings.sampleRateOverride, Is.EqualTo(22050));
            OptimizationModels.OptimizationPlanChange change = new OptimizationModels.OptimizationPlanChange(
                path, AssetDatabase.AssetPathToGUID(path),
                AssetDatabase.GetAssetDependencyHash(path).ToString(),
                OptimizationModels.AssetKind.Audio, "audio.sample-rate-setting",
                OptimizationModels.ChangeSafety.ReviewRequired,
                OptimizationModels.ImporterProperty.AudioSampleRateSetting,
                OptimizationModels.ImporterSettingScope.Default,
                OptimizationModels.OptimizationPropertyValue.FromInteger(
                    (int)AudioSampleRateSetting.PreserveSampleRate),
                OptimizationModels.OptimizationPropertyValue.FromInteger(
                    (int)AudioSampleRateSetting.OverrideSampleRate),
                "Use the already configured Hz.");
            OptimizationRestoreService restore = new OptimizationRestoreService();
            OptimizationModels.OptimizationApplyResult result = new OptimizationApplyService(restore)
                .ApplyApprovedReviewChanges(CreatePlan(config, change), new[] { change.SelectionKey });
            TrackRestorePoint(result.RestorePointPath);
            Assert.That(result.Status,
                Is.EqualTo(OptimizationModels.OptimizationApplyStatus.Succeeded), result.Message);
            importer = (AudioImporter)AssetImporter.GetAtPath(path);
            Assert.That(importer.defaultSampleSettings.sampleRateSetting,
                Is.EqualTo(AudioSampleRateSetting.OverrideSampleRate));
            Assert.That(importer.defaultSampleSettings.sampleRateOverride, Is.EqualTo(22050));
            Assert.That(AssetDatabase.LoadAssetAtPath<AudioClip>(path).frequency, Is.EqualTo(22050));
            result = restore.RestoreResult(result.RestorePointPath);
            Assert.That(result.Status,
                Is.EqualTo(OptimizationModels.OptimizationApplyStatus.Succeeded), result.Message);
            Assert.That(((AudioImporter)AssetImporter.GetAtPath(path)).defaultSampleSettings.sampleRateSetting,
                Is.EqualTo(AudioSampleRateSetting.PreserveSampleRate));
        }

        [Test]
        public void Apply_WhenTextureResolutionReduced_ChangesPayloadAndRestores()
        {
            OptimizationProjectConfig config = CreateActiveConfig();
            string path = _testRoot + "/Measured.png";
            Texture2D source = new Texture2D(256, 256, TextureFormat.RGBA32, false);
            try
            {
                File.WriteAllBytes(path, source.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(source);
            }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 256;
            importer.SaveAndReimport();
            Texture2D before = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            long beforeBytes = TextureSizeEstimator.EstimatePayloadBytes(
                before.width, before.height, false, before.graphicsFormat);
            OptimizationRestoreService restore = new OptimizationRestoreService();
            OptimizationModels.OptimizationApplyResult result = new OptimizationApplyService(restore)
                .ApplySafe(CreatePlan(config, CreateTextureMaxSizeChange(path, 256, 32)));
            TrackRestorePoint(result.RestorePointPath);
            Assert.That(result.Status,
                Is.EqualTo(OptimizationModels.OptimizationApplyStatus.Succeeded), result.Message);
            Texture2D after = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Assert.That(after.width, Is.EqualTo(32));
            long afterBytes = TextureSizeEstimator.EstimatePayloadBytes(
                after.width, after.height, false, after.graphicsFormat);
            Assert.That(afterBytes, Is.LessThan(beforeBytes));
            result = restore.RestoreResult(result.RestorePointPath);
            Assert.That(result.Status,
                Is.EqualTo(OptimizationModels.OptimizationApplyStatus.Succeeded), result.Message);
            Assert.That(AssetDatabase.LoadAssetAtPath<Texture2D>(path).width, Is.EqualTo(256));
        }

        [Test]
        public void Capture_WhenCancelled_DoesNotPublishPartialSnapshot()
        {
            CreateTextureAsset(_testRoot + "/Cancel.png", true);
            Assert.Throws<OperationCanceledException>(() =>
                new OptimizationInventoryService(new OptimizationPlatformResolver())
                    .Capture((path, progress) => true));
        }

        [TestCase(OptimizationModels.ImportAutomationMode.NewAssetsOnly, false)]
        [TestCase(OptimizationModels.ImportAutomationMode.EnforcePolicy, true)]
        public void Import_WhenReimported_RespectsModeAndManagedFields(
            OptimizationModels.ImportAutomationMode mode, bool shouldEnforce)
        {
            OptimizationProjectConfig config = CreateActiveConfig();
            ConfigureImportPolicy(config, mode, OptimizationModels.ManagedImportFields.TextureMaxSize);
            string path = _testRoot + "/Policy.png";
            CreateTextureAsset(path, false);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Assert.That(importer.maxTextureSize, Is.EqualTo(128));
            importer.maxTextureSize = 512;
            importer.isReadable = true;
            importer.SaveAndReimport();
            importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Assert.That(importer.maxTextureSize, Is.EqualTo(shouldEnforce ? 128 : 512));
            Assert.That(importer.isReadable, Is.True, "Unmanaged Read/Write must survive reimport.");
        }

        [Test]
        public void Policy_WhenPreviewedAndApplied_UsesSameChangesAndPreservesOverride()
        {
            OptimizationProjectConfig config = CreateActiveConfig();
            string path = _testRoot + "/Preview.png";
            CreateTextureAsset(path, true);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.maxTextureSize = 512;
            importer.isReadable = true;
            TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 256;
            importer.SetPlatformTextureSettings(android);
            importer.SaveAndReimport();
            ConfigureImportPolicy(config, OptimizationModels.ImportAutomationMode.Disabled,
                OptimizationModels.ManagedImportFields.TextureMaxSize);
            OptimizationModels.AnalysisResult analysis = new OptimizationAuditService(
                new OptimizationInventoryService(new OptimizationPlatformResolver()),
                new OptimizationRuleResolver()).Analyze(config);
            Assert.That(new List<OptimizationModels.OptimizationFinding>(analysis.Findings).Exists(
                finding => finding.AssetPath == path && finding.RuleId == "texture.read-write" &&
                           finding.Proposal == null), Is.True, "Audit must retain advisory observations.");
            OptimizationModels.OptimizationPlan plan = new OptimizationPlanBuilder().Build(analysis);
            OptimizationModels.OptimizationPlanChange selected = null;
            foreach (OptimizationModels.OptimizationPlanChange change in plan.Changes)
            {
                if (change.AssetPath == path)
                {
                    selected = change;
                    break;
                }
            }
            Assert.That(selected, Is.Not.Null);
            Assert.That(selected.ExpectedValue.IntegerValue, Is.EqualTo(512));
            Assert.That(selected.DesiredValue.IntegerValue, Is.EqualTo(128));
            Assert.That(selected.Scope, Is.EqualTo(OptimizationModels.ImporterSettingScope.Default));
            Assert.That(((TextureImporter)AssetImporter.GetAtPath(path)).maxTextureSize, Is.EqualTo(512),
                "Preview must not write import settings.");
            OptimizationImportPolicy.Apply(importer, config.Profiles[0]);
            Assert.That(importer.maxTextureSize, Is.EqualTo(selected.DesiredValue.IntegerValue));
            Assert.That(importer.GetPlatformTextureSettings("Android").maxTextureSize, Is.EqualTo(256));
        }

        [Test]
        public void Config_WhenLegacyAssetReimported_PreservesEnabledMode()
        {
            OptimizationProjectConfig config = CreateActiveConfig();
            ConfigureImportPolicy(config, OptimizationModels.ImportAutomationMode.Disabled,
                OptimizationModels.ManagedImportFields.None);
            OptimizationProjectConfig.ClearActive();
            string yaml = File.ReadAllText(_configPath);
            yaml = yaml.Replace("  importAutomationEnabled: 0", "  importAutomationEnabled: 1");
            yaml = System.Text.RegularExpressions.Regex.Replace(yaml,
                @"(?m)^  importPolicyVersion:.*\n", string.Empty);
            yaml = System.Text.RegularExpressions.Regex.Replace(yaml,
                @"(?m)^  importMode:.*\n", string.Empty);
            File.WriteAllText(_configPath, yaml);
            AssetDatabase.ImportAsset(_configPath,
                ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            config = AssetDatabase.LoadAssetAtPath<OptimizationProjectConfig>(_configPath);
            Assert.That(config.ImportMode, Is.EqualTo(OptimizationModels.ImportAutomationMode.EnforcePolicy));
            Assert.That(config.ApplyRulesOnImport, Is.True);
        }
   
        [Test]
        public void Policy_WhenEffectOrMusicProfile_SetsClipFlags()
        {
            OptimizationProjectConfig config = CreateActiveConfig();
            string path = _testRoot + "/Stereo.wav";
            WriteWav(path, 2);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);

            OptimizationImportPolicy.Apply(importer, config.FindProfile(OptimizationDefaultProfiles.SfxId));
            Assert.That(importer.forceToMono, Is.True);
            Assert.That(importer.loadInBackground, Is.False);
            Assert.That(importer.defaultSampleSettings.preloadAudioData, Is.True);
            Assert.That(importer.defaultSampleSettings.loadType, Is.EqualTo(AudioClipLoadType.DecompressOnLoad));

            OptimizationImportPolicy.Apply(importer, config.FindProfile(OptimizationDefaultProfiles.MusicStreamingId));
            Assert.That(importer.forceToMono, Is.False);
            Assert.That(importer.loadInBackground, Is.True);
            Assert.That(importer.defaultSampleSettings.preloadAudioData, Is.False);
            Assert.That(importer.defaultSampleSettings.loadType, Is.EqualTo(AudioClipLoadType.Streaming));
        }

        [Test]
        public void Import_WhenSpriteSheetReimported_KeepsMultiple()
        {
            OptimizationProjectConfig config = CreateActiveConfig();
            ConfigureImportPolicy(config, OptimizationModels.ImportAutomationMode.EnforcePolicy,
                OptimizationModels.ManagedImportFields.TextureSpriteMode);
            string path = _testRoot + "/Sheet.png";
            CreateTextureAsset(path, true);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.SaveAndReimport();

            importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Multiple),
                "Only a first import may switch a sheet to Single.");
        }
    }
}
