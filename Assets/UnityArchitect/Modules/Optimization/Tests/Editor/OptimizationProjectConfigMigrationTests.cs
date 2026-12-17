using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor.Tests
{
    public sealed class OptimizationProjectConfigMigrationTests
    {
        [Test]
        public void EnsureDefaults_WhenVersionThreeConfig_AddsAudioRolesAndSpriteMode()
        {
            OptimizationProjectConfig config = ScriptableObject.CreateInstance<OptimizationProjectConfig>();
            try
            {
                config.EnsureDefaults();
                var serialized = new SerializedObject(config);
                serialized.FindProperty("importPolicyVersion").intValue = 3;
                serialized.FindProperty("pathRules").arraySize = 0;
                SerializedProperty profiles = serialized.FindProperty("profiles");
                profiles.arraySize = 4;
                for (int index = 0; index < profiles.arraySize; index++)
                {
                    profiles.GetArrayElementAtIndex(index).FindPropertyRelative("managedFields").intValue =
                        (int)(OptimizationModels.ManagedImportFields.LegacyDefaults |
                              OptimizationModels.ManagedImportFields.TexturePlatformOverrides);
                }

                serialized.ApplyModifiedPropertiesWithoutUndo();

                config.EnsureDefaults();

                OptimizationModels.OptimizationProfile music =
                    config.FindProfile(OptimizationDefaultProfiles.MusicStreamingId);
                Assert.That(music.Manages(OptimizationModels.ManagedImportFields.AudioClipFlags), Is.True);
                Assert.That(music.AudioPreload, Is.False);
                Assert.That(config.FindProfile(OptimizationDefaultProfiles.BalancedId)
                    .Manages(OptimizationModels.ManagedImportFields.TextureSpriteMode), Is.True);
                Assert.That(config.FindProfile(OptimizationDefaultProfiles.BalancedId)
                    .Manages(OptimizationModels.ManagedImportFields.AudioClipFlags), Is.False);
                Assert.That(config.FindProfile(OptimizationDefaultProfiles.SfxId).AudioForceToMono, Is.True);
                Assert.That(config.PathRules.Count, Is.EqualTo(4));
                Assert.That(config.TryValidate(out string error), Is.True, error);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void EnsureDefaults_WhenFolderAlreadyHasRule_KeepsTheTeamRule()
        {
            OptimizationProjectConfig config = ScriptableObject.CreateInstance<OptimizationProjectConfig>();
            try
            {
                config.EnsureDefaults();
                var serialized = new SerializedObject(config);
                serialized.FindProperty("importPolicyVersion").intValue = 3;
                SerializedProperty rules = serialized.FindProperty("pathRules");
                rules.arraySize = 1;
                SerializedProperty rule = rules.GetArrayElementAtIndex(0);
                rule.FindPropertyRelative("pathPrefix").stringValue = "Assets/Game/Audio/Music";
                rule.FindPropertyRelative("profileId").stringValue = OptimizationDefaultProfiles.BalancedId;
                rule.FindPropertyRelative("matchAnywhere").boolValue = false;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                config.EnsureDefaults();

                Assert.That(config.PathRules.Count, Is.EqualTo(4));
                Assert.That(config.PathRules[0].ProfileId, Is.EqualTo(OptimizationDefaultProfiles.BalancedId));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }
    }
}
