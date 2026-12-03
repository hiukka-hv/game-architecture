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
        public void Window_SelectionAcrossPages_PairsAndConfigInvalidation()
        {
            OptimizationProjectConfig config = CreateActiveConfig();
            var changes = new List<OptimizationModels.OptimizationPlanChange>();
            for (int index = 0; index < 51; index++)
            {
                changes.Add(new OptimizationModels.OptimizationPlanChange(
                    "Assets/Test" + index, "guid" + index, "fingerprint",
                    OptimizationModels.AssetKind.Texture, "test",
                    OptimizationModels.ChangeSafety.ReviewRequired,
                    OptimizationModels.ImporterProperty.TextureMaxSize,
                    OptimizationModels.ImporterSettingScope.Default,
                    OptimizationModels.OptimizationPropertyValue.FromInteger(512),
                    OptimizationModels.OptimizationPropertyValue.FromInteger(256), "Test"));
            }
            foreach (var property in new[] {
                OptimizationModels.ImporterProperty.AudioSampleRateSetting,
                OptimizationModels.ImporterProperty.AudioSampleRateOverride })
            {
                changes.Add(new OptimizationModels.OptimizationPlanChange(
                    "Assets/Audio", "audio-guid", "fingerprint",
                    OptimizationModels.AssetKind.Audio, "test",
                    OptimizationModels.ChangeSafety.ReviewRequired, property,
                    OptimizationModels.ImporterSettingScope.Default,
                    OptimizationModels.OptimizationPropertyValue.FromInteger(0),
                    OptimizationModels.OptimizationPropertyValue.FromInteger(
                        property == OptimizationModels.ImporterProperty.AudioSampleRateSetting
                            ? (int)AudioSampleRateSetting.OverrideSampleRate : 22050), "Test"));
            }
            var window = ScriptableObject.CreateInstance<OptimizerWindow>();
            try
            {
                window.Show();
                window.CreateGUI();
                SetWindowField(window, "_config", config);
                SetWindowField(window, "_plan", CreatePlan(config, changes.ToArray()));
                var pageField = typeof(OptimizerWindow).GetField("_page", BindingFlags.Instance | BindingFlags.NonPublic);
                pageField.SetValue(window, Enum.Parse(pageField.FieldType, "Plan"));
                InvokeWindow(window, "DrawPage");
                ClickWindowButton(window, "Select All");
                var selection = (HashSet<string>)typeof(OptimizerWindow)
                    .GetField("_approvedReviewChangeKeys", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(window);
                Assert.That(selection.Count, Is.EqualTo(53));
                ClickWindowButton(window, "Next");
                Assert.That(window.rootVisualElement.Query<Toggle>().ToList().Count, Is.EqualTo(3));
                ClickWindowButton(window, "Clear Selection");
                Assert.That(selection.Count, Is.Zero);
                var toggles = window.rootVisualElement.Query<Toggle>().ToList();
                toggles[1].value = true;
                Assert.That(selection.Count, Is.EqualTo(2), "Sample-rate policy and Hz must be paired.");
                SetWindowField(window, "_isSnapshotStale", true);
                InvokeWindow(window, "DrawPage");
                Assert.That(FindWindowButton(window, "Select All").enabledInHierarchy, Is.False);
                Assert.That(window.rootVisualElement.Query<Toggle>().ToList().TrueForAll(
                    toggle => !toggle.enabledInHierarchy), Is.True);
                InvokeWindow(window, "InvalidateAnalysisForConfigEdit");
                InvokeWindow(window, "DrawPage");
                Assert.That(selection.Count, Is.Zero);
                Assert.That(window.rootVisualElement.Query<Toggle>().ToList(), Is.Empty);
            }
            finally
            {
                window.Close();
            }
        }

        private static void SetWindowField(OptimizerWindow window, string name, object value)
        {
            typeof(OptimizerWindow).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(window, value);
        }

        private static void InvokeWindow(OptimizerWindow window, string name)
        {
            typeof(OptimizerWindow).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(window, null);
        }

        private static Button FindWindowButton(OptimizerWindow window, string text)
        {
            return window.rootVisualElement.Query<Button>().ToList().Find(button => button.text == text);
        }

        private static void ClickWindowButton(OptimizerWindow window, string text)
        {
            Button button = FindWindowButton(window, text);
            Assert.That(button, Is.Not.Null, text);
            Assert.That(button.enabledInHierarchy, Is.True, text);
            using (var click = NavigationSubmitEvent.GetPooled())
            {
                click.target = button;
                button.SendEvent(click);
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

    }
}
