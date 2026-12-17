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
        private void ConfigureImportPolicy(OptimizationProjectConfig config,
            OptimizationModels.ImportAutomationMode mode, OptimizationModels.ManagedImportFields fields)
        {
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("importMode").enumValueIndex = (int)mode;
            SerializedProperty profile = serialized.FindProperty("profiles").GetArrayElementAtIndex(0);
            profile.FindPropertyRelative("managedFields").intValue = (int)fields;
            profile.FindPropertyRelative("maxTextureSize").intValue = 128;
            // Scope enforcement to owned test assets so project assets are never policy targets.
            SerializedProperty rules = serialized.FindProperty("pathRules");
            rules.arraySize = 1;
            SerializedProperty rule = rules.GetArrayElementAtIndex(0);
            rule.FindPropertyRelative("pathPrefix").stringValue = _testRoot;
            rule.FindPropertyRelative("assetKind").enumValueIndex = (int)OptimizationModels.AssetKind.Texture;
            rule.FindPropertyRelative("profileId").stringValue = config.Profiles[0].Id;
            profile = serialized.FindProperty("profiles").GetArrayElementAtIndex(1);
            profile.FindPropertyRelative("managedFields").intValue = 0;
            serialized.FindProperty("defaultProfileId").stringValue = config.Profiles[1].Id;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        private OptimizationProjectConfig CreateActiveConfig()
        {
            var config =
                ScriptableObject.CreateInstance<OptimizationProjectConfig>();
            AssetDatabase.CreateAsset(config, _configPath);
            config.EnsureDefaults();
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            config.SetAsActive();
            return config;
        }

        private static OptimizationModels.OptimizationPlan CreatePlan(
            OptimizationProjectConfig config,
            params OptimizationModels.OptimizationPlanChange[] changes)
        {
            Assert.That(
                config.TryGetIdentity(
                    out string configGuid,
                    out string configFingerprint),
                Is.True);

            var gateway = new OptimizationImporterGateway();
            if (!gateway.TryGetActivePlatform(
                    out OptimizationModels.PlatformDescriptor platform,
                    out string platformError))
            {
                Assert.Ignore(platformError);
            }

            return new OptimizationModels.OptimizationPlan(
                configGuid,
                configFingerprint,
                platform,
                DateTime.UtcNow,
                changes);
        }

        private static OptimizationModels.OptimizationPlanChange
            CreateTextureMaxSizeChange(
                string assetPath,
                int expectedMaxSize,
                int desiredMaxSize)
        {
            string guid = AssetDatabase.AssetPathToGUID(assetPath);
            Assert.That(guid, Is.Not.Empty);

            var gateway = new OptimizationImporterGateway();
            Assert.That(
                gateway.TryGetAssetFingerprint(
                    assetPath,
                    out string fingerprint,
                    out string fingerprintError),
                Is.True,
                fingerprintError);

            return new OptimizationModels.OptimizationPlanChange(
                assetPath,
                guid,
                fingerprint,
                OptimizationModels.AssetKind.Texture,
                "test.texture-max-size",
                OptimizationModels.ChangeSafety.Safe,
                OptimizationModels.ImporterProperty.TextureMaxSize,
                OptimizationModels.ImporterSettingScope.Default,
                OptimizationModels.OptimizationPropertyValue.FromInteger(
                    expectedMaxSize),
                OptimizationModels.OptimizationPropertyValue.FromInteger(
                    desiredMaxSize),
                "Integration test exact max-size change.");
        }

        private static OptimizationModels.OptimizationPlanChange
            CreateTextureCompressionQualityChange(
                string assetPath,
                int expectedQuality,
                int desiredQuality)
        {
            string guid = AssetDatabase.AssetPathToGUID(assetPath);
            Assert.That(guid, Is.Not.Empty);

            var gateway = new OptimizationImporterGateway();
            Assert.That(
                gateway.TryGetAssetFingerprint(
                    assetPath,
                    out string fingerprint,
                    out string fingerprintError),
                Is.True,
                fingerprintError);

            return new OptimizationModels.OptimizationPlanChange(
                assetPath,
                guid,
                fingerprint,
                OptimizationModels.AssetKind.Texture,
                "test.texture-compression-quality",
                OptimizationModels.ChangeSafety.ReviewRequired,
                OptimizationModels.ImporterProperty.TextureCompressionQuality,
                OptimizationModels.ImporterSettingScope.Default,
                OptimizationModels.OptimizationPropertyValue.FromInteger(
                    expectedQuality),
                OptimizationModels.OptimizationPropertyValue.FromInteger(
                    desiredQuality),
                "Integration test exact compression-quality change.");
        }

        private static void CreateTextureAsset(
            string assetPath,
            bool suppressPostprocessor)
        {
            byte[] png = CreatePngBytes();
            if (suppressPostprocessor)
            {
                using (OptimizationAssetPostprocessor.Suppress(
                           new[] { assetPath }))
                {
                    WriteAndImportTexture(assetPath, png);
                }

                return;
            }

            WriteAndImportTexture(assetPath, png);
        }

        /// <summary>Writes a 0.1 s, 16-bit, 44.1 kHz PCM sine clip.</summary>
        private static void WriteWav(string path, short channels)
        {
            const int frames = 4410;
            int dataBytes = frames * channels * 2;
            using (var writer = new BinaryWriter(File.Create(path)))
            {
                writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + dataBytes);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(16);
                writer.Write((short)1);
                writer.Write(channels);
                writer.Write(44100);
                writer.Write(44100 * channels * 2);
                writer.Write((short)(channels * 2));
                writer.Write((short)16);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                writer.Write(dataBytes);
                for (int index = 0; index < frames * channels; index++)
                {
                    writer.Write((short)(Math.Sin(index * 0.1d) * 10000));
                }
            }
        }

        private static byte[] CreatePngBytes()
        {
            var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            try
            {
                var pixels = new Color32[16];
                for (int index = 0; index < pixels.Length; index++)
                {
                    pixels[index] = index % 2 == 0
                        ? new Color32(30, 120, 220, 255)
                        : new Color32(220, 80, 30, 255);
                }

                texture.SetPixels32(pixels);
                texture.Apply(false, false);
                return texture.EncodeToPNG();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        private static void WriteAndImportTexture(
            string assetPath,
            byte[] png)
        {
            File.WriteAllBytes(Path.GetFullPath(assetPath), png);
            AssetDatabase.ImportAsset(
                assetPath,
                ImportAssetOptions.ForceSynchronousImport |
                ImportAssetOptions.ForceUpdate);
        }

        private static TextureImporterState CaptureTextureState(
            string assetPath)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as
                TextureImporter;
            Assert.That(importer, Is.Not.Null, assetPath);
            return new TextureImporterState(importer);
        }

        private static void AssertTextureStateEquals(
            TextureImporterState expected,
            TextureImporterState actual)
        {
            Assert.That(
                actual.MaxTextureSize,
                Is.EqualTo(expected.MaxTextureSize));
            AssertTextureStateEqualsExceptMaxSize(expected, actual);
        }

        private static void AssertTextureStateEqualsExceptMaxSize(
            TextureImporterState expected,
            TextureImporterState actual)
        {
            Assert.That(actual.IsReadable, Is.EqualTo(expected.IsReadable));
            Assert.That(actual.HasMipMaps, Is.EqualTo(expected.HasMipMaps));
            Assert.That(
                actual.TextureCompression,
                Is.EqualTo(expected.TextureCompression));
            Assert.That(
                actual.CompressionQuality,
                Is.EqualTo(expected.CompressionQuality));
            Assert.That(actual.Srgb, Is.EqualTo(expected.Srgb));
            Assert.That(
                actual.AlphaSource,
                Is.EqualTo(expected.AlphaSource));
            Assert.That(
                actual.AlphaIsTransparency,
                Is.EqualTo(expected.AlphaIsTransparency));
            Assert.That(actual.WrapMode, Is.EqualTo(expected.WrapMode));
            Assert.That(actual.FilterMode, Is.EqualTo(expected.FilterMode));
            Assert.That(actual.AnisoLevel, Is.EqualTo(expected.AnisoLevel));
        }

        private static void AssertTextureStateEqualsExceptCompressionQuality(
            TextureImporterState expected,
            TextureImporterState actual)
        {
            Assert.That(
                actual.MaxTextureSize,
                Is.EqualTo(expected.MaxTextureSize));
            Assert.That(actual.IsReadable, Is.EqualTo(expected.IsReadable));
            Assert.That(actual.HasMipMaps, Is.EqualTo(expected.HasMipMaps));
            Assert.That(
                actual.TextureCompression,
                Is.EqualTo(expected.TextureCompression));
            Assert.That(actual.Srgb, Is.EqualTo(expected.Srgb));
            Assert.That(
                actual.AlphaSource,
                Is.EqualTo(expected.AlphaSource));
            Assert.That(
                actual.AlphaIsTransparency,
                Is.EqualTo(expected.AlphaIsTransparency));
            Assert.That(actual.WrapMode, Is.EqualTo(expected.WrapMode));
            Assert.That(actual.FilterMode, Is.EqualTo(expected.FilterMode));
            Assert.That(actual.AnisoLevel, Is.EqualTo(expected.AnisoLevel));
        }

        private static int GetDifferentMaxSize(int current)
        {
            return current == 1024 ? 512 : 1024;
        }

        private static int GetDifferentCompressionQuality(int current)
        {
            return current == 50 ? 70 : 50;
        }

        private static string CreateMissingGuid()
        {
            string guid;
            do
            {
                guid = Guid.NewGuid().ToString("N");
            }
            while (!string.IsNullOrEmpty(AssetDatabase.GUIDToAssetPath(guid)));

            return guid;
        }

        private static string GetActiveConfigGuid()
        {
            if (!OptimizationProjectConfig.TryGetActive(
                    out OptimizationProjectConfig config))
            {
                return string.Empty;
            }

            string path = AssetDatabase.GetAssetPath(config);
            return string.IsNullOrEmpty(path)
                ? string.Empty
                : AssetDatabase.AssetPathToGUID(path);
        }

        private void RestorePreviousActiveConfig()
        {
            OptimizationProjectConfig.ClearActive();
            if (string.IsNullOrEmpty(_previousActiveConfigGuid))
            {
                return;
            }

            string path = AssetDatabase.GUIDToAssetPath(
                _previousActiveConfigGuid);
            OptimizationProjectConfig previous =
                AssetDatabase.LoadAssetAtPath<OptimizationProjectConfig>(path);
            if (previous != null)
            {
                previous.SetAsActive();
            }
        }

        private void DeleteTestRoot()
        {
            if (!string.IsNullOrEmpty(_testRoot) &&
                AssetDatabase.IsValidFolder(_testRoot))
            {
                AssetDatabase.DeleteAsset(_testRoot);
            }
        }

        private void TrackRestorePoint(string path)
        {
            if (!string.IsNullOrEmpty(path))
            {
                _ownedRestorePointPaths.Add(path.Replace('\\', '/'));
            }
        }

        private void DeleteOwnedRestorePoints()
        {
            foreach (string path in _ownedRestorePointPaths)
            {
                if (IsPathInRestoreDirectory(path) && File.Exists(path))
                {
                    File.Delete(path);
                }
            }

            if (!_restoreDirectoryExisted &&
                Directory.Exists(OptimizationRestoreService.RestoreDirectory) &&
                Directory.GetFileSystemEntries(
                    OptimizationRestoreService.RestoreDirectory).Length == 0)
            {
                Directory.Delete(
                    OptimizationRestoreService.RestoreDirectory,
                    false);
            }
        }

        private static bool IsPathInRestoreDirectory(string path)
        {
            string root = Path.GetFullPath(
                    OptimizationRestoreService.RestoreDirectory)
                .TrimEnd(Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            string candidate = Path.GetFullPath(path);
            return candidate.StartsWith(
                root,
                StringComparison.OrdinalIgnoreCase);
        }

        private static HashSet<string> GetRestorePointFiles()
        {
            var paths = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            if (!Directory.Exists(OptimizationRestoreService.RestoreDirectory))
            {
                return paths;
            }

            string[] files = Directory.GetFiles(
                OptimizationRestoreService.RestoreDirectory,
                "*.json",
                SearchOption.TopDirectoryOnly);
            for (int index = 0; index < files.Length; index++)
            {
                paths.Add(files[index].Replace('\\', '/'));
            }

            return paths;
        }

        private sealed class TextureImporterState
        {
            public TextureImporterState(TextureImporter importer)
            {
                MaxTextureSize = importer.maxTextureSize;
                IsReadable = importer.isReadable;
                HasMipMaps = importer.mipmapEnabled;
                TextureCompression = importer.textureCompression;
                CompressionQuality = importer.compressionQuality;
                Srgb = importer.sRGBTexture;
                AlphaSource = importer.alphaSource;
                AlphaIsTransparency = importer.alphaIsTransparency;
                WrapMode = importer.wrapMode;
                FilterMode = importer.filterMode;
                AnisoLevel = importer.anisoLevel;
            }

            public int MaxTextureSize { get; }
            public bool IsReadable { get; }
            public bool HasMipMaps { get; }
            public TextureImporterCompression TextureCompression { get; }
            public int CompressionQuality { get; }
            public bool Srgb { get; }
            public TextureImporterAlphaSource AlphaSource { get; }
            public bool AlphaIsTransparency { get; }
            public TextureWrapMode WrapMode { get; }
            public FilterMode FilterMode { get; }
            public int AnisoLevel { get; }
        }
    }
}
