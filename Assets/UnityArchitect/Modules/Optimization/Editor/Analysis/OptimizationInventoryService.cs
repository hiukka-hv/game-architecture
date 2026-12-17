using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed class OptimizationInventoryService
    {
        private readonly OptimizationPlatformResolver _platformResolver;

        public OptimizationInventoryService(
            OptimizationPlatformResolver platformResolver)
        {
            _platformResolver = platformResolver ??
                throw new ArgumentNullException(nameof(platformResolver));
        }

        public OptimizationAssetSnapshot Capture(
            Func<string, float, bool> shouldCancel = null, bool useDefaultSettings = false)
        {
            var assets = new List<OptimizationAssetSnapshot.AssetRecord>();
            OptimizationModels.PlatformDescriptor platform =
                _platformResolver.ResolveActive();
            CaptureTextures(assets, platform, shouldCancel, useDefaultSettings);
            CaptureAudio(assets, platform, shouldCancel, useDefaultSettings);
            assets.Sort((left, right) => string.Compare(
                left.AssetPath,
                right.AssetPath,
                StringComparison.OrdinalIgnoreCase));

            return new OptimizationAssetSnapshot(
                DateTime.UtcNow,
                Application.unityVersion,
                platform,
                assets);
        }

        private static void CaptureTextures(
            List<OptimizationAssetSnapshot.AssetRecord> assets,
            OptimizationModels.PlatformDescriptor platform,
            Func<string, float, bool> shouldCancel, bool useDefaultSettings)
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D");
            for (int index = 0; index < guids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[index]);
                if (shouldCancel?.Invoke(path, index / (float)Math.Max(1, guids.Length)) == true)
                {
                    throw new OperationCanceledException("Asset analysis cancelled.");
                }
                if (!IsProjectAsset(path))
                {
                    continue;
                }

                TextureImporter importer =
                    AssetImporter.GetAtPath(path) as TextureImporter;
                Texture2D texture =
                    AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (importer == null || texture == null)
                {
                    continue;
                }

                assets.Add(CreateTextureRecord(
                    path, guids[index], importer, texture, platform, useDefaultSettings));
            }
        }

        private static OptimizationAssetSnapshot.AssetRecord CreateTextureRecord(
            string path,
            string guid,
            TextureImporter importer,
            Texture2D texture,
            OptimizationModels.PlatformDescriptor platform,
            bool useDefaultSettings)
        {
            bool canReadOverride = !useDefaultSettings && platform.IsSupported &&
                !string.IsNullOrEmpty(platform.ImporterPlatformName);
            TextureImporterPlatformSettings platformSettings =
                canReadOverride
                    ? importer.GetPlatformTextureSettings(
                        platform.ImporterPlatformName)
                    : null;
            bool usesOverride = platformSettings != null &&
                                platformSettings.overridden;
            OptimizationAssetSnapshot.AssetRecord record = new OptimizationAssetSnapshot.AssetRecord(
                path,
                guid,
                OptimizationModels.AssetKind.Texture,
                GetFileSize(path))
            {
                NativeMemoryBytes = GetNativeMemorySize(texture),
                ImportedGraphicsFormat = texture.graphicsFormat,
                StateFingerprint = GetStateFingerprint(path),
                SettingScope = usesOverride
                    ? OptimizationModels.ImporterSettingScope
                        .PlatformOverride
                    : OptimizationModels.ImporterSettingScope.Default,
                Width = texture.width,
                Height = texture.height,
                IsReadable = importer.isReadable,
                HasMipMaps = importer.mipmapEnabled,
                MaxTextureSize = usesOverride
                    ? platformSettings.maxTextureSize
                    : importer.maxTextureSize,
                TextureCompression = usesOverride
                    ? platformSettings.textureCompression
                    : importer.textureCompression,
                TextureType = importer.textureType,
                TextureCompressionQuality = usesOverride
                    ? platformSettings.compressionQuality
                    : importer.compressionQuality,
                TextureFormat = usesOverride
                    ? platformSettings.format
                    : TextureImporterFormat.Automatic,
                SpriteImportMode = importer.textureType == TextureImporterType.Sprite
                    ? importer.spriteImportMode
                    : SpriteImportMode.None,
                SpriteCount = CountSprites(path, importer)
            };
            OptimizationImportPolicy.CaptureNamedOverrides(record, importer);
            return record;
        }

        private static void CaptureAudio(
            List<OptimizationAssetSnapshot.AssetRecord> assets,
            OptimizationModels.PlatformDescriptor platform,
            Func<string, float, bool> shouldCancel, bool useDefaultSettings)
        {
            string[] guids = AssetDatabase.FindAssets("t:AudioClip");
            for (int index = 0; index < guids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[index]);
                if (shouldCancel?.Invoke(path, index / (float)Math.Max(1, guids.Length)) == true)
                {
                    throw new OperationCanceledException("Asset analysis cancelled.");
                }
                if (!IsProjectAsset(path))
                {
                    continue;
                }

                AudioImporter importer =
                    AssetImporter.GetAtPath(path) as AudioImporter;
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (importer == null || clip == null)
                {
                    continue;
                }

                bool usesOverride = !useDefaultSettings && platform.IsSupported &&
                    platform.Group != BuildTargetGroup.Unknown &&
                    importer.ContainsSampleSettingsOverride(platform.Group);
                AudioImporterSampleSettings settings =
                    usesOverride
                        ? importer.GetOverrideSampleSettings(platform.Group)
                        : importer.defaultSampleSettings;
                var record = new OptimizationAssetSnapshot.AssetRecord(
                    path,
                    guids[index],
                    OptimizationModels.AssetKind.Audio,
                    GetFileSize(path))
                {
                    NativeMemoryBytes = GetNativeMemorySize(clip),
                    StateFingerprint = GetStateFingerprint(path),
                    SettingScope = usesOverride
                        ? OptimizationModels.ImporterSettingScope
                            .PlatformOverride
                        : OptimizationModels.ImporterSettingScope.Default,
                    AudioLengthSeconds = clip.length,
                    AudioChannels = clip.channels,
                    AudioFrequency = clip.frequency,
                    AudioLoadType = settings.loadType,
                    AudioCompressionFormat = settings.compressionFormat,
                    AudioQuality = settings.quality,
                    AudioSampleRateSetting = settings.sampleRateSetting,
                    AudioSampleRateOverride = ToSafeSampleRate(
                        settings.sampleRateOverride),
                    AudioForceToMono = importer.forceToMono,
                    AudioPreload = settings.preloadAudioData,
                    AudioLoadInBackground = importer.loadInBackground
                };
                assets.Add(record);
            }
        }

        private static int CountSprites(string path, TextureImporter importer)
        {
            if (importer.textureType != TextureImporterType.Sprite)
            {
                return 0;
            }

            int count = 0;
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetRepresentationsAtPath(path))
            {
                if (asset is Sprite)
                {
                    count++;
                }
            }

            return count;
        }

        private static int ToSafeSampleRate(uint value)
        {
            return value > int.MaxValue ? int.MaxValue : (int)value;
        }

        private static bool IsProjectAsset(string path)
        {
            return !string.IsNullOrEmpty(path) && path.StartsWith(
                "Assets/",
                StringComparison.OrdinalIgnoreCase);
        }

        private static long GetFileSize(string assetPath)
        {
            try
            {
                return File.Exists(assetPath)
                    ? new FileInfo(assetPath).Length
                    : 0L;
            }
            catch (IOException)
            {
                return 0L;
            }
            catch (UnauthorizedAccessException)
            {
                return 0L;
            }
        }

        private static string GetStateFingerprint(string assetPath)
        {
            return AssetDatabase.GetAssetDependencyHash(assetPath).ToString();
        }

        private static long GetNativeMemorySize(UnityEngine.Object asset)
        {
            if (asset == null)
            {
                return 0L;
            }

            try
            {
                return Math.Max(0L, Profiler.GetRuntimeMemorySizeLong(asset));
            }
            catch (InvalidOperationException)
            {
                return 0L;
            }
            catch (NotSupportedException)
            {
                return 0L;
            }
        }
    }
}
