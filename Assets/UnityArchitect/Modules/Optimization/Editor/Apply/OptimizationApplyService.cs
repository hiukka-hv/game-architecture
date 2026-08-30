using System;
using System.Collections.Generic;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed class OptimizationApplyService
    {
        private readonly OptimizationRestoreService _restoreService;

        public OptimizationApplyService(
            OptimizationRestoreService restoreService)
        {
            _restoreService = restoreService ??
                throw new ArgumentNullException(nameof(restoreService));
        }

        public int ApplySafe(
            IReadOnlyList<OptimizationModels.OptimizationChange> changes,
            out string restorePointPath)
        {
            EnsureEditorReady();
            var safeChanges =
                new List<OptimizationModels.OptimizationChange>();
            if (changes != null)
            {
                for (int index = 0; index < changes.Count; index++)
                {
                    OptimizationModels.OptimizationChange change =
                        changes[index];
                    if (change != null &&
                        change.Safety == OptimizationModels.ChangeSafety.Safe)
                    {
                        safeChanges.Add(change);
                    }
                }
            }

            restorePointPath = _restoreService.CreateRestorePoint(safeChanges);
            int applied = 0;

            using (OptimizationAssetPostprocessor.Suppress())
            {
                for (int index = 0; index < safeChanges.Count; index++)
                {
                    if (Apply(safeChanges[index]))
                    {
                        applied++;
                    }
                }
            }

            return applied;
        }

        private static bool Apply(
            OptimizationModels.OptimizationChange change)
        {
            AssetImporter importer = AssetImporter.GetAtPath(change.AssetPath);
            if (importer == null || change.Profile == null)
            {
                return false;
            }

            Undo.RegisterCompleteObjectUndo(
                importer,
                "Apply Safe Optimization Settings");

            switch (change.Kind)
            {
                case OptimizationModels.ChangeKind.TextureSettings:
                    if (!(importer is TextureImporter textureImporter))
                    {
                        return false;
                    }

                    ApplyTexture(textureImporter, change.Profile);
                    break;
                case OptimizationModels.ChangeKind.AudioSettings:
                    if (!(importer is AudioImporter audioImporter))
                    {
                        return false;
                    }

                    ApplyAudio(audioImporter, change.Profile);
                    break;
                default:
                    return false;
            }

            EditorUtility.SetDirty(importer);
            AssetDatabase.WriteImportSettingsIfDirty(change.AssetPath);
            AssetDatabase.ImportAsset(
                change.AssetPath,
                ImportAssetOptions.ForceUpdate);
            return true;
        }

        internal static void ApplyTexture(
            TextureImporter importer,
            OptimizationModels.OptimizationProfile profile)
        {
            importer.maxTextureSize = profile.MaxTextureSize;
            importer.textureCompression = profile.TextureCompression;
            importer.compressionQuality =
                profile.TextureCompressionQuality;

            OptimizationModels.PlatformDescriptor platform =
                new OptimizationPlatformResolver().ResolveActive();
            TextureImporterPlatformSettings platformSettings =
                importer.GetPlatformTextureSettings(
                    platform.ImporterPlatformName);
            if (platformSettings.overridden)
            {
                platformSettings.maxTextureSize = profile.MaxTextureSize;
                platformSettings.textureCompression =
                    profile.TextureCompression;
                platformSettings.compressionQuality =
                    profile.TextureCompressionQuality;
                importer.SetPlatformTextureSettings(platformSettings);
            }
        }

        internal static void ApplyAudio(
            AudioImporter importer,
            OptimizationModels.OptimizationProfile profile)
        {
            AudioImporterSampleSettings settings =
                importer.defaultSampleSettings;
            settings.loadType = profile.AudioLoadType;
            settings.compressionFormat = profile.AudioCompressionFormat;
            settings.quality = profile.AudioQuality;
            settings.sampleRateSetting = profile.AudioSampleRateSetting;
            if (settings.sampleRateSetting ==
                AudioSampleRateSetting.OverrideSampleRate)
            {
                settings.sampleRateOverride =
                    (uint)Math.Max(1, profile.AudioSampleRateOverride);
            }

            importer.defaultSampleSettings = settings;

            OptimizationModels.PlatformDescriptor platform =
                new OptimizationPlatformResolver().ResolveActive();
            if (!importer.ContainsSampleSettingsOverride(platform.Group))
            {
                return;
            }

            AudioImporterSampleSettings overrideSettings =
                importer.GetOverrideSampleSettings(platform.Group);
            overrideSettings.loadType = profile.AudioLoadType;
            overrideSettings.compressionFormat =
                profile.AudioCompressionFormat;
            overrideSettings.quality = profile.AudioQuality;
            overrideSettings.sampleRateSetting =
                profile.AudioSampleRateSetting;
            if (overrideSettings.sampleRateSetting ==
                AudioSampleRateSetting.OverrideSampleRate)
            {
                overrideSettings.sampleRateOverride =
                    (uint)Math.Max(1, profile.AudioSampleRateOverride);
            }

            importer.SetOverrideSampleSettings(
                platform.Group,
                overrideSettings);
        }

        private static void EnsureEditorReady()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
            {
                throw new InvalidOperationException(
                    "Optimization changes are unavailable while the Editor " +
                    "is playing, compiling, or updating assets.");
            }
        }
    }
}
