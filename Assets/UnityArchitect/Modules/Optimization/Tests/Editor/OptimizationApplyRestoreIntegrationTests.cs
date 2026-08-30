using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor.Tests
{
    [NonParallelizable]
    public sealed class OptimizationApplyRestoreIntegrationTests
    {
        private const string TestFolderPrefix =
            "__UnityArchitectOptimizationIntegrationTests";

        private readonly HashSet<string> _ownedRestorePointPaths =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private string _previousActiveConfigGuid;
        private string _testRoot;
        private string _configPath;
        private bool _restoreDirectoryExisted;

        [SetUp]
        public void SetUp()
        {
            _ownedRestorePointPaths.Clear();
            _restoreDirectoryExisted = Directory.Exists(
                OptimizationRestoreService.RestoreDirectory);
            _previousActiveConfigGuid = GetActiveConfigGuid();

            OptimizationProjectConfig.ClearActive();
            string folderName = TestFolderPrefix + "-" +
                                Guid.NewGuid().ToString("N");
            _testRoot = "Assets/" + folderName;
            _configPath =
                _testRoot + "/OptimizationProjectConfig.asset";
            string folderGuid = AssetDatabase.CreateFolder(
                "Assets",
                folderName);
            Assert.That(folderGuid, Is.Not.Empty);
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                OptimizationProjectConfig.ClearActive();
                DeleteTestRoot();
                DeleteOwnedRestorePoints();
            }
            finally
            {
                RestorePreviousActiveConfig();
            }
        }

        [Test]
        public void Import_WithNewDefaultActiveConfig_DoesNotMutateTexture()
        {
            string controlPath = _testRoot + "/Control.png";
            string importedPath = _testRoot + "/Imported.png";

            CreateTextureAsset(controlPath, true);
            TextureImporterState expected = CaptureTextureState(controlPath);

            OptimizationProjectConfig config = CreateActiveConfig();
            Assert.That(config.ApplyRulesOnImport, Is.False);
            Assert.That(config.Profiles, Is.Not.Empty);

            // This import intentionally runs through the postprocessor. It
            // must remain a Unity-default import while automation is off.
            CreateTextureAsset(importedPath, false);
            TextureImporterState actual = CaptureTextureState(importedPath);

            AssertTextureStateEquals(expected, actual);
        }

        [Test]
        public void ApplySafe_TextureMaxSize_ChangesOnlyFieldAndRestores()
        {
            string texturePath = _testRoot + "/RoundTrip.png";
            OptimizationProjectConfig config = CreateActiveConfig();
            CreateTextureAsset(texturePath, true);

            TextureImporterState before = CaptureTextureState(texturePath);
            int desiredMaxSize = GetDifferentMaxSize(before.MaxTextureSize);
            OptimizationModels.OptimizationPlan plan = CreatePlan(
                config,
                CreateTextureMaxSizeChange(
                    texturePath,
                    before.MaxTextureSize,
                    desiredMaxSize));

            var restoreService = new OptimizationRestoreService();
            var applyService = new OptimizationApplyService(restoreService);
            OptimizationModels.OptimizationApplyResult applyResult =
                applyService.ApplySafe(plan);
            TrackRestorePoint(applyResult.RestorePointPath);

            Assert.That(
                applyResult.Status,
                Is.EqualTo(
                    OptimizationModels.OptimizationApplyStatus.Succeeded),
                applyResult.Message);
            Assert.That(applyResult.AppliedAssetCount, Is.EqualTo(1));
            Assert.That(File.Exists(applyResult.RestorePointPath), Is.True);

            TextureImporterState applied = CaptureTextureState(texturePath);
            Assert.That(applied.MaxTextureSize, Is.EqualTo(desiredMaxSize));
            AssertTextureStateEqualsExceptMaxSize(before, applied);

            var gateway = new OptimizationImporterGateway();
            Assert.That(
                gateway.TryReadRestorePoint(
                    applyResult.RestorePointPath,
                    out OptimizationImporterGateway.RestorePointState
                        committed,
                    out string readError),
                Is.True,
                readError);
            Assert.That(committed.isCommitted, Is.True);
            Assert.That(committed.isRestored, Is.False);
            Assert.That(committed.assets, Has.Count.EqualTo(1));
            Assert.That(committed.assets[0].properties, Has.Count.EqualTo(1));

            OptimizationModels.OptimizationApplyResult restoreResult =
                restoreService.RestoreResult(applyResult.RestorePointPath);

            Assert.That(
                restoreResult.Status,
                Is.EqualTo(
                    OptimizationModels.OptimizationApplyStatus.Succeeded),
                restoreResult.Message);
            Assert.That(restoreResult.AppliedAssetCount, Is.EqualTo(1));
            AssertTextureStateEquals(
                before,
                CaptureTextureState(texturePath));

            Assert.That(
                gateway.TryReadRestorePoint(
                    applyResult.RestorePointPath,
                    out OptimizationImporterGateway.RestorePointState
                        restored,
                    out readError),
                Is.True,
                readError);
            Assert.That(restored.isCommitted, Is.True);
            Assert.That(restored.isRestored, Is.True);
        }

        [Test]
        public void ApplyApproved_TextureCompressionQuality_ChangesAndRestores()
        {
            string texturePath = _testRoot + "/QualityRoundTrip.png";
            OptimizationProjectConfig config = CreateActiveConfig();
            CreateTextureAsset(texturePath, true);

            TextureImporterState before = CaptureTextureState(texturePath);
            int desiredQuality = GetDifferentCompressionQuality(
                before.CompressionQuality);
            OptimizationModels.OptimizationPlanChange change =
                CreateTextureCompressionQualityChange(
                    texturePath,
                    before.CompressionQuality,
                    desiredQuality);
            OptimizationModels.OptimizationPlan plan = CreatePlan(
                config,
                change);

            var restoreService = new OptimizationRestoreService();
            var applyService = new OptimizationApplyService(restoreService);
            OptimizationModels.OptimizationApplyResult applyResult =
                applyService.ApplyApprovedReviewChanges(
                    plan,
                    new[] { change.SelectionKey });
            TrackRestorePoint(applyResult.RestorePointPath);

            Assert.That(
                applyResult.Status,
                Is.EqualTo(
                    OptimizationModels.OptimizationApplyStatus.Succeeded),
                applyResult.Message);
            TextureImporterState applied = CaptureTextureState(texturePath);
            Assert.That(applied.CompressionQuality, Is.EqualTo(desiredQuality));
            AssertTextureStateEqualsExceptCompressionQuality(before, applied);

            OptimizationModels.OptimizationApplyResult restoreResult =
                restoreService.RestoreResult(applyResult.RestorePointPath);
            Assert.That(
                restoreResult.Status,
                Is.EqualTo(
                    OptimizationModels.OptimizationApplyStatus.Succeeded),
                restoreResult.Message);
            AssertTextureStateEquals(
                before,
                CaptureTextureState(texturePath));
        }

        [Test]
        public void ApplySafe_WithMissingAsset_RejectsBeforeValidMutation()
        {
            string validPath = _testRoot + "/AValid.png";
            string missingPath = _testRoot + "/ZMissing.png";
            OptimizationProjectConfig config = CreateActiveConfig();
            CreateTextureAsset(validPath, true);

            TextureImporterState before = CaptureTextureState(validPath);
            int desiredMaxSize = GetDifferentMaxSize(before.MaxTextureSize);
            OptimizationModels.OptimizationPlanChange validChange =
                CreateTextureMaxSizeChange(
                    validPath,
                    before.MaxTextureSize,
                    desiredMaxSize);
            OptimizationModels.OptimizationPlanChange missingChange =
                new OptimizationModels.OptimizationPlanChange(
                    missingPath,
                    CreateMissingGuid(),
                    "missing-asset-state",
                    OptimizationModels.AssetKind.Texture,
                    "test.texture-max-size.missing",
                    OptimizationModels.ChangeSafety.Safe,
                    OptimizationModels.ImporterProperty.TextureMaxSize,
                    OptimizationModels.ImporterSettingScope.Default,
                    OptimizationModels.OptimizationPropertyValue.FromInteger(
                        before.MaxTextureSize),
                    OptimizationModels.OptimizationPropertyValue.FromInteger(
                        desiredMaxSize),
                    "Integration test missing asset.");
            OptimizationModels.OptimizationPlan plan = CreatePlan(
                config,
                validChange,
                missingChange);

            var restoreService = new OptimizationRestoreService();
            HashSet<string> restorePointsBefore = GetRestorePointFiles();
            OptimizationModels.OptimizationApplyResult result =
                new OptimizationApplyService(restoreService).ApplySafe(plan);
            TrackRestorePoint(result.RestorePointPath);

            Assert.That(
                result.Status,
                Is.EqualTo(
                    OptimizationModels.OptimizationApplyStatus
                        .RejectedStale),
                result.Message);
            Assert.That(result.AppliedAssetCount, Is.Zero);
            Assert.That(result.RestorePointPath, Is.Empty);
            AssertTextureStateEquals(
                before,
                CaptureTextureState(validPath));
            Assert.That(
                GetRestorePointFiles().SetEquals(restorePointsBefore),
                Is.True,
                "A rejected preflight must not persist a restore point.");
        }

        [Test]
        public void Restore_WithInterruptedPreparedPoint_RecoversBeforeValue()
        {
            string texturePath = _testRoot + "/Interrupted.png";
            OptimizationProjectConfig config = CreateActiveConfig();
            CreateTextureAsset(texturePath, true);

            TextureImporterState before = CaptureTextureState(texturePath);
            int desiredMaxSize = GetDifferentMaxSize(before.MaxTextureSize);
            OptimizationModels.OptimizationPlanChange change =
                CreateTextureMaxSizeChange(
                    texturePath,
                    before.MaxTextureSize,
                    desiredMaxSize);
            OptimizationModels.OptimizationPlan plan = CreatePlan(
                config,
                change);
            var state = new OptimizationImporterGateway.AssetState
            {
                assetGuid = change.AssetGuid,
                assetPath = change.AssetPath,
                assetKind = (int)change.AssetKind,
                preApplyFingerprint = change.AssetStateFingerprint,
                postApplyFingerprint = string.Empty,
                properties = new List<
                    OptimizationImporterGateway.PropertyState>
                {
                    new OptimizationImporterGateway.PropertyState
                    {
                        property = (int)change.Property,
                        scope = (int)change.Scope,
                        beforeValue = OptimizationImporterGateway.ValueState
                            .FromModel(change.ExpectedValue),
                        afterValue = OptimizationImporterGateway.ValueState
                            .FromModel(change.DesiredValue)
                    }
                }
            };
            var restoreService = new OptimizationRestoreService();
            Assert.That(
                restoreService.TryCreatePreparedRestorePoint(
                    plan,
                    new List<OptimizationImporterGateway.AssetState> { state },
                    out OptimizationImporterGateway.RestorePointState point,
                    out string restorePointPath,
                    out string prepareError),
                Is.True,
                prepareError);
            TrackRestorePoint(restorePointPath);

            var gateway = new OptimizationImporterGateway();
            using (OptimizationAssetPostprocessor.Suppress(
                       new[] { texturePath }))
            {
                Assert.That(
                    gateway.TryWriteAsset(
                        state,
                        point.platform,
                        OptimizationImporterGateway.StoredValueSelection.After,
                        true,
                        null,
                        out string ignoredPath,
                        out string writeError),
                    Is.True,
                    writeError);
            }

            Assert.That(
                CaptureTextureState(texturePath).MaxTextureSize,
                Is.EqualTo(desiredMaxSize));

            OptimizationModels.OptimizationApplyResult result =
                restoreService.RestoreResult(restorePointPath);

            Assert.That(
                result.Status,
                Is.EqualTo(
                    OptimizationModels.OptimizationApplyStatus.Succeeded),
                result.Message);
            AssertTextureStateEquals(
                before,
                CaptureTextureState(texturePath));
            Assert.That(
                gateway.TryReadRestorePoint(
                    restorePointPath,
                    out OptimizationImporterGateway.RestorePointState recovered,
                    out string readError),
                Is.True,
                readError);
            Assert.That(recovered.isCommitted, Is.False);
            Assert.That(recovered.isRestored, Is.True);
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
            Assert.Multiple(() =>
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
            });
        }

        private static void AssertTextureStateEqualsExceptCompressionQuality(
            TextureImporterState expected,
            TextureImporterState actual)
        {
            Assert.Multiple(() =>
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
            });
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
