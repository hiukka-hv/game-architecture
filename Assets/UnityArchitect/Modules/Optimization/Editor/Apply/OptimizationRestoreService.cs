using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed class OptimizationRestoreService
    {
        internal const string RestoreDirectory =
            "Library/UnityArchitect/Optimization/RestorePoints";

        public string CreateRestorePoint(
            IReadOnlyList<OptimizationModels.OptimizationChange> changes)
        {
            if (changes == null || changes.Count == 0)
            {
                return string.Empty;
            }

            var restorePoint = new RestorePoint
            {
                createdAtUtc = DateTime.UtcNow.ToString("O")
            };
            var paths = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);

            for (int index = 0; index < changes.Count; index++)
            {
                OptimizationModels.OptimizationChange change = changes[index];
                if (change == null || !paths.Add(change.AssetPath))
                {
                    continue;
                }

                ImporterState state = Capture(change.AssetPath);
                if (state != null)
                {
                    restorePoint.importers.Add(state);
                }
            }

            if (restorePoint.importers.Count == 0)
            {
                return string.Empty;
            }

            Directory.CreateDirectory(RestoreDirectory);
            string fileName =
                $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-" +
                $"{Guid.NewGuid():N}.json";
            string path = Path.Combine(RestoreDirectory, fileName);
            File.WriteAllText(
                path,
                JsonUtility.ToJson(restorePoint, true));
            return path.Replace('\\', '/');
        }

        public IReadOnlyList<string> GetRestorePoints()
        {
            if (!Directory.Exists(RestoreDirectory))
            {
                return Array.Empty<string>();
            }

            string[] paths = Directory.GetFiles(
                RestoreDirectory,
                "*.json",
                SearchOption.TopDirectoryOnly);
            Array.Sort(paths, StringComparer.OrdinalIgnoreCase);
            Array.Reverse(paths);
            for (int index = 0; index < paths.Length; index++)
            {
                paths[index] = paths[index].Replace('\\', '/');
            }

            return paths;
        }

        public int RestoreLatest()
        {
            IReadOnlyList<string> restorePoints = GetRestorePoints();
            return restorePoints.Count == 0
                ? 0
                : Restore(restorePoints[0]);
        }

        internal int Restore(string restorePointPath)
        {
            EnsureEditorReady();
            if (string.IsNullOrEmpty(restorePointPath) ||
                !File.Exists(restorePointPath))
            {
                return 0;
            }

            RestorePoint restorePoint = JsonUtility.FromJson<RestorePoint>(
                File.ReadAllText(restorePointPath));
            if (restorePoint == null)
            {
                return 0;
            }

            int restored = 0;
            using (OptimizationAssetPostprocessor.Suppress())
            {
                for (int index = 0;
                     index < restorePoint.importers.Count;
                     index++)
                {
                    if (Restore(restorePoint.importers[index]))
                    {
                        restored++;
                    }
                }
            }

            return restored;
        }

        private static ImporterState Capture(string assetPath)
        {
            AssetImporter importer = AssetImporter.GetAtPath(assetPath);
            if (importer is TextureImporter textureImporter)
            {
                OptimizationModels.PlatformDescriptor platform =
                    new OptimizationPlatformResolver().ResolveActive();
                TextureImporterPlatformSettings overrideSettings =
                    textureImporter.GetPlatformTextureSettings(
                        platform.ImporterPlatformName);
                return new ImporterState
                {
                    assetPath = assetPath,
                    importerType = "texture",
                    textureMaxSize = textureImporter.maxTextureSize,
                    textureCompression =
                        (int)textureImporter.textureCompression,
                    textureCompressionQuality =
                        textureImporter.compressionQuality,
                    textureReadable = textureImporter.isReadable,
                    textureMipMaps = textureImporter.mipmapEnabled,
                    platformName = platform.ImporterPlatformName,
                    textureHadOverride = overrideSettings.overridden,
                    textureOverrideMaxSize = overrideSettings.maxTextureSize,
                    textureOverrideCompression =
                        (int)overrideSettings.textureCompression,
                    textureOverrideCompressionQuality =
                        overrideSettings.compressionQuality,
                    textureOverrideFormat = (int)overrideSettings.format
                };
            }

            if (importer is AudioImporter audioImporter)
            {
                OptimizationModels.PlatformDescriptor platform =
                    new OptimizationPlatformResolver().ResolveActive();
                AudioImporterSampleSettings settings =
                    audioImporter.defaultSampleSettings;
                bool hasOverride = audioImporter
                    .ContainsSampleSettingsOverride(platform.Group);
                AudioImporterSampleSettings overrideSettings =
                    audioImporter.GetOverrideSampleSettings(platform.Group);
                return new ImporterState
                {
                    assetPath = assetPath,
                    importerType = "audio",
                    audioLoadType = (int)settings.loadType,
                    audioCompressionFormat =
                        (int)settings.compressionFormat,
                    audioQuality = settings.quality,
                    audioSampleRateSetting =
                        (int)settings.sampleRateSetting,
                    audioSampleRateOverride = settings.sampleRateOverride,
                    audioPlatformGroup = (int)platform.Group,
                    audioHadOverride = hasOverride,
                    audioOverrideLoadType =
                        (int)overrideSettings.loadType,
                    audioOverrideCompressionFormat =
                        (int)overrideSettings.compressionFormat,
                    audioOverrideQuality = overrideSettings.quality,
                    audioOverrideSampleRateSetting =
                        (int)overrideSettings.sampleRateSetting,
                    audioOverrideSampleRateOverride =
                        overrideSettings.sampleRateOverride
                };
            }

            return null;
        }

        private static bool Restore(ImporterState state)
        {
            if (state == null || string.IsNullOrEmpty(state.assetPath))
            {
                return false;
            }

            AssetImporter importer = AssetImporter.GetAtPath(state.assetPath);
            if (importer == null)
            {
                return false;
            }

            Undo.RegisterCompleteObjectUndo(
                importer,
                "Restore Optimization Import Settings");

            if (importer is TextureImporter textureImporter &&
                state.importerType == "texture")
            {
                textureImporter.maxTextureSize = state.textureMaxSize;
                textureImporter.textureCompression =
                    (TextureImporterCompression)state.textureCompression;
                textureImporter.compressionQuality =
                    state.textureCompressionQuality;
                textureImporter.isReadable = state.textureReadable;
                textureImporter.mipmapEnabled = state.textureMipMaps;
                RestoreTextureOverride(textureImporter, state);
            }
            else if (importer is AudioImporter audioImporter &&
                     state.importerType == "audio")
            {
                AudioImporterSampleSettings settings =
                    audioImporter.defaultSampleSettings;
                settings.loadType =
                    (AudioClipLoadType)state.audioLoadType;
                settings.compressionFormat =
                    (AudioCompressionFormat)state.audioCompressionFormat;
                settings.quality = state.audioQuality;
                settings.sampleRateSetting =
                    (AudioSampleRateSetting)state.audioSampleRateSetting;
                settings.sampleRateOverride = state.audioSampleRateOverride;
                audioImporter.defaultSampleSettings = settings;
                RestoreAudioOverride(audioImporter, state);
            }
            else
            {
                return false;
            }

            EditorUtility.SetDirty(importer);
            AssetDatabase.WriteImportSettingsIfDirty(state.assetPath);
            AssetDatabase.ImportAsset(
                state.assetPath,
                ImportAssetOptions.ForceUpdate);
            return true;
        }

        private static void RestoreTextureOverride(
            TextureImporter importer,
            ImporterState state)
        {
            if (string.IsNullOrEmpty(state.platformName))
            {
                return;
            }

            if (!state.textureHadOverride)
            {
                importer.ClearPlatformTextureSettings(state.platformName);
                return;
            }

            TextureImporterPlatformSettings settings =
                importer.GetPlatformTextureSettings(state.platformName);
            settings.overridden = true;
            settings.maxTextureSize = state.textureOverrideMaxSize;
            settings.textureCompression =
                (TextureImporterCompression)
                    state.textureOverrideCompression;
            settings.compressionQuality =
                state.textureOverrideCompressionQuality;
            settings.format =
                (TextureImporterFormat)state.textureOverrideFormat;
            importer.SetPlatformTextureSettings(settings);
        }

        private static void RestoreAudioOverride(
            AudioImporter importer,
            ImporterState state)
        {
            BuildTargetGroup group =
                (BuildTargetGroup)state.audioPlatformGroup;
            if (!state.audioHadOverride)
            {
                importer.ClearSampleSettingOverride(group);
                return;
            }

            AudioImporterSampleSettings settings =
                importer.GetOverrideSampleSettings(group);
            settings.loadType =
                (AudioClipLoadType)state.audioOverrideLoadType;
            settings.compressionFormat =
                (AudioCompressionFormat)
                    state.audioOverrideCompressionFormat;
            settings.quality = state.audioOverrideQuality;
            settings.sampleRateSetting =
                (AudioSampleRateSetting)
                    state.audioOverrideSampleRateSetting;
            settings.sampleRateOverride =
                state.audioOverrideSampleRateOverride;
            importer.SetOverrideSampleSettings(group, settings);
        }

        private static void EnsureEditorReady()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
            {
                throw new InvalidOperationException(
                    "Importer restore is unavailable while the Editor is " +
                    "playing, compiling, or updating assets.");
            }
        }

        [Serializable]
        private sealed class RestorePoint
        {
            public string createdAtUtc;
            public List<ImporterState> importers =
                new List<ImporterState>();
        }

        [Serializable]
        private sealed class ImporterState
        {
            public string assetPath;
            public string importerType;
            public int textureMaxSize;
            public int textureCompression;
            public int textureCompressionQuality;
            public bool textureReadable;
            public bool textureMipMaps;
            public string platformName;
            public bool textureHadOverride;
            public int textureOverrideMaxSize;
            public int textureOverrideCompression;
            public int textureOverrideCompressionQuality;
            public int textureOverrideFormat;
            public int audioLoadType;
            public int audioCompressionFormat;
            public float audioQuality;
            public int audioSampleRateSetting;
            public uint audioSampleRateOverride;
            public int audioPlatformGroup;
            public bool audioHadOverride;
            public int audioOverrideLoadType;
            public int audioOverrideCompressionFormat;
            public float audioOverrideQuality;
            public int audioOverrideSampleRateSetting;
            public uint audioOverrideSampleRateOverride;
        }
    }
}
