using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor.Tests
{
    public sealed class OptimizationProjectConfigTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void ProfileSelection_WhenCommitted_SupportsUndoAndRejectsStaleMenu(bool rule)
        {
            OptimizationProjectConfig config = ScriptableObject.CreateInstance<OptimizationProjectConfig>();
            UnityEditor.Editor editor = null;
            try
            {
                config.EnsureDefaults();
                SerializedObject serialized = new SerializedObject(config);
                string path = "defaultProfileId";
                if (rule)
                {
                    serialized.FindProperty("pathRules").arraySize = 1;
                    path = "pathRules.Array.data[0].profileId";
                }
                serialized.FindProperty(path).stringValue = config.Profiles[0].Id;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                string before = serialized.FindProperty(path).stringValue;
                string desired = config.Profiles[1].Id;
                editor = UnityEditor.Editor.CreateEditor(config);
                MethodInfo select = editor.GetType().GetMethod("SelectProfile",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(select, Is.Not.Null, "The production config Inspector must own selection.");
                string snapshot = EditorJsonUtility.ToJson(config);
                Undo.IncrementCurrentGroup();
                select.Invoke(editor, new object[] { desired, path, snapshot });
                Undo.FlushUndoRecordObjects();
                serialized.Update();
                Assert.That(serialized.FindProperty(path).stringValue, Is.EqualTo(desired));
                Undo.PerformUndo();
                serialized.Update();
                Assert.That(serialized.FindProperty(path).stringValue, Is.EqualTo(before));

                snapshot = EditorJsonUtility.ToJson(config);
                serialized.FindProperty("profiles").GetArrayElementAtIndex(1)
                    .FindPropertyRelative("displayName").stringValue = "Changed while menu is open";
                serialized.ApplyModifiedPropertiesWithoutUndo();
                select.Invoke(editor, new object[] { desired, path, snapshot });
                serialized.Update();
                Assert.That(serialized.FindProperty(path).stringValue, Is.EqualTo(before));

                serialized.FindProperty("profiles").GetArrayElementAtIndex(2)
                    .FindPropertyRelative("id").stringValue = desired;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                select.Invoke(editor, new object[] { desired, path, EditorJsonUtility.ToJson(config) });
                serialized.Update();
                Assert.That(serialized.FindProperty(path).stringValue, Is.EqualTo(before),
                    "Ambiguous profile IDs cannot be committed.");
            }
            finally
            {
                Undo.ClearUndo(config);
                if (editor != null)
                {
                    Object.DestroyImmediate(editor);
                }
                Object.DestroyImmediate(config);
            }
        }

        [TestCase("textureCompression", OptimizationModels.ManagedImportFields.TextureCompression)]
        [TestCase("audioCompressionFormat", OptimizationModels.ManagedImportFields.AudioCompressionFormat)]
        [TestCase("audioSampleRateSetting", OptimizationModels.ManagedImportFields.AudioSampleRate)]
        [TestCase("audioLoadType", OptimizationModels.ManagedImportFields.AudioLoadType)]
        public void Validation_OnlyRejectsInvalidEnumsWhenManaged(
            string field, OptimizationModels.ManagedImportFields managed)
        {
            var config = ScriptableObject.CreateInstance<OptimizationProjectConfig>();
            try
            {
                config.EnsureDefaults();
                var serialized = new SerializedObject(config);
                var profile = serialized.FindProperty("profiles").GetArrayElementAtIndex(0);
                profile.FindPropertyRelative(field).intValue = int.MaxValue;
                profile.FindPropertyRelative("textureFormat").intValue = int.MaxValue;
                profile.FindPropertyRelative("streamingThresholdSeconds").floatValue = -1f;
                profile.FindPropertyRelative("managedFields").intValue = 0;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(config.TryValidate(out string error), Is.True, error);
                serialized.Update();
                profile.FindPropertyRelative("managedFields").intValue = (int)managed;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(config.TryValidate(out error), Is.False);
                Assert.That(error, Does.Contain("managed field"));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void EnsureDefaults_WhenConfigIsNew_CreatesBuiltInProfiles()
        {
            OptimizationProjectConfig config =
                ScriptableObject.CreateInstance<OptimizationProjectConfig>();

            try
            {
                config.EnsureDefaults();

                Assert.That(config.ApplyRulesOnImport, Is.False);
                Assert.That(config.Profiles.Count, Is.EqualTo(5));
                Assert.That(
                    config.FindProfile(OptimizationDefaultProfiles.MusicStreamingId).AudioLoadType,
                    Is.EqualTo(AudioClipLoadType.Streaming));
                Assert.That(
                    config.FindProfile(OptimizationDefaultProfiles.BalancedId),
                    Is.Not.Null);
                Assert.That(
                    config.FindProfile(
                        OptimizationDefaultProfiles.SizeFocusedId),
                    Is.Not.Null);
                Assert.That(
                    config.FindProfile(
                        OptimizationDefaultProfiles.VisualQualityId),
                    Is.Not.Null);
                for (int index = 0; index < config.Profiles.Count; index++)
                {
                    Assert.That(
                        config.Profiles[index].TryValidate(out string error),
                        Is.True,
                        error);
                }
                Assert.That(config.TryValidate(out string configError),
                    Is.True,
                    configError);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void DefaultProfiles_SizeFocused_UsesSmallerAndroidBlocksThanIos()
        {
            OptimizationModels.OptimizationProfile profile = OptimizationDefaultProfiles.Create()
                .Find(candidate => candidate.Id == OptimizationDefaultProfiles.SizeFocusedId);

            Assert.That(profile.TryValidate(out string error), Is.True, error);
            Assert.That(profile.TextureOverrides[0].PlatformName, Is.EqualTo("Android"));
            Assert.That(profile.TextureOverrides[0].Format, Is.EqualTo(TextureImporterFormat.ASTC_8x8));
            Assert.That(profile.TextureOverrides[1].PlatformName, Is.EqualTo("iPhone"));
            Assert.That(profile.TextureOverrides[1].Format, Is.EqualTo(TextureImporterFormat.ASTC_6x6));
        }

        [TestCase(128, false, TextureImporterType.Sprite, TextureImporterFormat.ASTC_4x4)]
        [TestCase(1024, false, TextureImporterType.NormalMap, TextureImporterFormat.ASTC_6x6)]
        [TestCase(1024, true, TextureImporterType.Sprite, TextureImporterFormat.ASTC_6x6)]
        [TestCase(2048, false, TextureImporterType.Default, TextureImporterFormat.ASTC_8x8)]
        [TestCase(0, true, TextureImporterType.Sprite, TextureImporterFormat.ASTC_6x6)]
        public void SizeFocusedAndroid_ResolvesFormatByTexture(
            int sourceSize, bool hasAlpha, TextureImporterType type, TextureImporterFormat expected)
        {
            OptimizationModels.TexturePlatformOverride android = OptimizationDefaultProfiles
                .CreateOverrides(OptimizationDefaultProfiles.SizeFocusedId)[0];

            android.Resolve(new OptimizationModels.TextureFacts(sourceSize, hasAlpha, type),
                out TextureImporterFormat format, out int maxSize);

            Assert.That(format, Is.EqualTo(expected));
            Assert.That(maxSize, Is.EqualTo(1024));
        }

        [Test]
        public void Balanced_AlphaTextureUsesFourByFour_OpaqueLargeUsesRowFormat()
        {
            OptimizationModels.TexturePlatformOverride ios = OptimizationDefaultProfiles
                .CreateOverrides(OptimizationDefaultProfiles.BalancedId)[1];

            ios.Resolve(new OptimizationModels.TextureFacts(1024, true, TextureImporterType.Sprite),
                out TextureImporterFormat alphaFormat, out _);
            ios.Resolve(new OptimizationModels.TextureFacts(1024, false, TextureImporterType.Default),
                out TextureImporterFormat opaqueFormat, out _);

            Assert.That(alphaFormat, Is.EqualTo(TextureImporterFormat.ASTC_4x4));
            Assert.That(opaqueFormat, Is.EqualTo(TextureImporterFormat.ASTC_6x6));
        }

        [Test]
        public void EnsureDefaults_WhenVersionTwoConfig_AddsRulesOnlyToRowsWithoutRules()
        {
            OptimizationProjectConfig config = ScriptableObject.CreateInstance<OptimizationProjectConfig>();
            try
            {
                config.EnsureDefaults();
                var serialized = new SerializedObject(config);
                serialized.FindProperty("importPolicyVersion").intValue = 2;
                SerializedProperty rows = serialized.FindProperty("profiles").GetArrayElementAtIndex(0)
                    .FindPropertyRelative("textureOverrides");
                rows.GetArrayElementAtIndex(0).FindPropertyRelative("formatRules").arraySize = 0;
                SerializedProperty ownRules = rows.GetArrayElementAtIndex(1).FindPropertyRelative("formatRules");
                ownRules.arraySize = 1;
                ownRules.GetArrayElementAtIndex(0).FindPropertyRelative("maxSourceSize").intValue = 64;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                config.EnsureDefaults();

                OptimizationModels.OptimizationProfile balanced = config.FindProfile(OptimizationDefaultProfiles.BalancedId);
                Assert.That(balanced.TextureOverrides[0].FormatRules.Count, Is.EqualTo(3));
                Assert.That(balanced.TextureOverrides[1].FormatRules.Count, Is.EqualTo(1));
                Assert.That(balanced.TextureOverrides[1].FormatRules[0].MaxSourceSize, Is.EqualTo(64));
                Assert.That(config.TryValidate(out string error), Is.True, error);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void InitializeNew_UsesNewAssetsOnlyImport()
        {
            OptimizationProjectConfig config = ScriptableObject.CreateInstance<OptimizationProjectConfig>();
            try
            {
                config.InitializeNew();

                Assert.That(config.ImportMode, Is.EqualTo(OptimizationModels.ImportAutomationMode.NewAssetsOnly));
                Assert.That(config.DefaultProfileId, Is.EqualTo(OptimizationDefaultProfiles.BalancedId));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void EnsureDefaults_WhenVersionOneConfig_AddsMobileDefaultsOnlyToBuiltInProfiles()
        {
            OptimizationProjectConfig config = ScriptableObject.CreateInstance<OptimizationProjectConfig>();
            try
            {
                config.EnsureDefaults();
                var serialized = new SerializedObject(config);
                serialized.FindProperty("importPolicyVersion").intValue = 1;
                SerializedProperty profiles = serialized.FindProperty("profiles");
                profiles.arraySize = 2;
                SerializedProperty balanced = profiles.GetArrayElementAtIndex(0);
                balanced.FindPropertyRelative("textureOverrides").arraySize = 0;
                balanced.FindPropertyRelative("managedFields").intValue =
                    (int)OptimizationModels.ManagedImportFields.LegacyDefaults;
                SerializedProperty custom = profiles.GetArrayElementAtIndex(1);
                custom.FindPropertyRelative("id").stringValue = "custom";
                custom.FindPropertyRelative("textureOverrides").arraySize = 0;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                config.EnsureDefaults();

                OptimizationModels.OptimizationProfile upgraded = config.FindProfile(OptimizationDefaultProfiles.BalancedId);
                Assert.That(upgraded.TextureOverrides.Count, Is.EqualTo(2));
                Assert.That(upgraded.Manages(OptimizationModels.ManagedImportFields.TexturePlatformOverrides), Is.True);
                Assert.That(config.FindProfile("custom").TextureOverrides, Is.Empty);
                Assert.That(config.FindProfile(OptimizationDefaultProfiles.MusicStreamingId), Is.Not.Null);
                Assert.That(config.TryValidate(out string error), Is.True, error);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void CalculateFingerprint_WhenDefaultsAreEnsured_IsStable()
        {
            OptimizationProjectConfig config =
                ScriptableObject.CreateInstance<OptimizationProjectConfig>();

            try
            {
                config.EnsureDefaults();
                string firstJson = EditorJsonUtility.ToJson(config);
                string firstFingerprint = config.CalculateFingerprint();

                config.EnsureDefaults();

                Assert.That(EditorJsonUtility.ToJson(config),
                    Is.EqualTo(firstJson));
                Assert.That(config.CalculateFingerprint(),
                    Is.EqualTo(firstFingerprint));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void Profile_WhenTextureMaxSizeIsInvalid_FailsValidation()
        {
            OptimizationModels.OptimizationProfile profile =
                OptimizationModels.OptimizationProfile.Create(
                    "invalid",
                    "Invalid",
                    1000,
                    70,
                    0.7f,
                    AudioClipLoadType.CompressedInMemory);

            Assert.That(profile.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("power of two"));
        }

        [Test]
        public void TryValidate_WhenRuleReferencesUnknownProfile_Fails()
        {
            OptimizationProjectConfig config =
                ScriptableObject.CreateInstance<OptimizationProjectConfig>();
            try
            {
                config.EnsureDefaults();
                AddRule(
                    config,
                    "Assets/UI",
                    OptimizationModels.AssetKind.Texture,
                    "missing-profile",
                    false);

                Assert.That(config.TryValidate(out string error), Is.False);
                Assert.That(error, Does.Contain("does not exist"));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void TryValidate_WhenRulePathHasEmptySegment_Fails()
        {
            OptimizationProjectConfig config =
                ScriptableObject.CreateInstance<OptimizationProjectConfig>();
            try
            {
                config.EnsureDefaults();
                AddRule(
                    config,
                    "Assets/UI//Menu",
                    OptimizationModels.AssetKind.Texture,
                    OptimizationDefaultProfiles.BalancedId,
                    false);

                Assert.That(config.TryValidate(out string error), Is.False);
                Assert.That(error, Does.Contain("invalid path segment"));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void TryValidate_WhenBudgetIdsDifferOnlyByCase_Fails()
        {
            OptimizationProjectConfig config =
                ScriptableObject.CreateInstance<OptimizationProjectConfig>();
            try
            {
                config.EnsureDefaults();
                AddBudget(config, "ExampleTarget", 10f, 0f, 0f, 0f);
                AddBudget(config, "exampletarget", 20f, 0f, 0f, 0f);

                Assert.That(config.TryValidate(out string error), Is.False);
                Assert.That(error, Does.Contain("duplicated"));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void TryValidate_WhenBudgetValueIsNegative_Fails()
        {
            OptimizationProjectConfig config =
                ScriptableObject.CreateInstance<OptimizationProjectConfig>();
            try
            {
                config.EnsureDefaults();
                AddBudget(config, "*", -1f, 0f, 0f, 0f);

                Assert.That(config.TryValidate(out string error), Is.False);
                Assert.That(error, Does.Contain("non-negative"));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void ResolveSizeBudget_ExactZeroBudgetOverridesWildcard()
        {
            OptimizationProjectConfig config =
                ScriptableObject.CreateInstance<OptimizationProjectConfig>();
            try
            {
                config.EnsureDefaults();
                AddBudget(config, "*", 50f, 10f, 10f, 5f);
                AddBudget(config, "ExampleTarget", 0f, 0f, 0f, 0f);
                var platform = new OptimizationModels.PlatformDescriptor(
                    "ExampleTarget",
                    "Example Target",
                    BuildTarget.StandaloneWindows64,
                    BuildTargetGroup.Standalone,
                    "Standalone",
                    true,
                    true);

                Assert.That(
                    config.TryResolveSizeBudget(
                        platform,
                        out OptimizationSizeSnapshot.Budget budget),
                    Is.True);
                Assert.That(budget.IsExactMatch, Is.True);
                Assert.That(budget.ConfiguredPlatformId,
                    Is.EqualTo("ExampleTarget"));
                Assert.That(budget.IsEnabled, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void ResolveSizeBudget_WhenExactIsMissing_UsesWildcard()
        {
            OptimizationProjectConfig config =
                ScriptableObject.CreateInstance<OptimizationProjectConfig>();
            try
            {
                config.EnsureDefaults();
                AddBudget(config, "*", 12.5f, 0f, 0f, 0f);
                var platform = new OptimizationModels.PlatformDescriptor(
                    "FutureTarget",
                    "Future Target",
                    BuildTarget.StandaloneWindows64,
                    BuildTargetGroup.Standalone,
                    "Standalone",
                    true,
                    true);

                Assert.That(
                    config.TryResolveSizeBudget(
                        platform,
                        out OptimizationSizeSnapshot.Budget budget),
                    Is.True);
                Assert.That(budget.IsExactMatch, Is.False);
                Assert.That(budget.TotalBuildBytes,
                    Is.EqualTo(13107200L));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        private static void AddRule(
            OptimizationProjectConfig config,
            string pathPrefix,
            OptimizationModels.AssetKind assetKind,
            string profileId,
            bool isExcluded)
        {
            var serialized = new SerializedObject(config);
            SerializedProperty rules = serialized.FindProperty("pathRules");
            int index = rules.arraySize;
            rules.InsertArrayElementAtIndex(index);
            SerializedProperty rule = rules.GetArrayElementAtIndex(index);
            rule.FindPropertyRelative("pathPrefix").stringValue = pathPrefix;
            rule.FindPropertyRelative("assetKind").enumValueIndex =
                (int)assetKind;
            rule.FindPropertyRelative("profileId").stringValue = profileId;
            rule.FindPropertyRelative("isExcluded").boolValue = isExcluded;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddBudget(
            OptimizationProjectConfig config,
            string platformId,
            float totalBuildMegabytes,
            float textureTotalMegabytes,
            float audioTotalMegabytes,
            float singleAssetMegabytes)
        {
            var serialized = new SerializedObject(config);
            SerializedProperty budgets = serialized.FindProperty("sizeBudgets");
            int index = budgets.arraySize;
            budgets.InsertArrayElementAtIndex(index);
            SerializedProperty budget = budgets.GetArrayElementAtIndex(index);
            budget.FindPropertyRelative("platformId").stringValue = platformId;
            budget.FindPropertyRelative("totalBuildMegabytes").floatValue =
                totalBuildMegabytes;
            budget.FindPropertyRelative("textureTotalMegabytes").floatValue =
                textureTotalMegabytes;
            budget.FindPropertyRelative("audioTotalMegabytes").floatValue =
                audioTotalMegabytes;
            budget.FindPropertyRelative("singleAssetMegabytes").floatValue =
                singleAssetMegabytes;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
