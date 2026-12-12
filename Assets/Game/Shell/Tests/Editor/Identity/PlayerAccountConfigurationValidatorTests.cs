using Game.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Authentication;

namespace Game.Tests
{
    public sealed class PlayerAccountConfigurationValidatorTests
    {
        private const string Project = "11111111-1111-1111-1111-111111111111";

        [TestCase("", Project, "sandbox", "Client ID")]
        [TestCase("sdk-client", "", "sandbox", "Link")]
        [TestCase("sdk-client", "invalid", "sandbox", "Link")]
        [TestCase("sdk-client", Project, "", "environment")]
        [TestCase("sdk-client", Project, " sandbox ", "environment")]
        [TestCase("sdk-client", Project, "sandbox", "")]
        public void Validate_WhenSdkConfigurationProvided_ReturnsActionableReason(
            string sdkClient, string project, string environment, string expected)
        {
            UnityPlayerAuthenticationConfig config = ScriptableObject.CreateInstance<UnityPlayerAuthenticationConfig>();
            try
            {
                SerializedObject serialized = new SerializedObject(config);
                serialized.FindProperty("environmentName").stringValue = environment;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                string error = PlayerAccountConfigurationValidator.Validate(config, sdkClient, project);
                if (expected.Length == 0)
                {
                    Assert.That(error, Is.Empty);
                }
                else
                {
                    Assert.That(error, Does.Contain(expected));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void GetConfiguredClientId_WhenReadingInstalledSdk_MatchesSdkSerializedSettings()
        {
            UnityEngine.Object settings = AssetDatabase.LoadMainAssetAtPath(
                "Assets/Resources/UnityPlayerAccountSettings.asset");
            string expected = settings == null ? string.Empty :
                new SerializedObject(settings).FindProperty("clientId").stringValue.Trim();
            Assert.That(UnityPlayerAccountsSignInProvider.GetConfiguredClientId(), Is.EqualTo(expected));
        }

        [Test]
        public void Config_WhenInspectingFields_OnlyEnvironmentNeedsInput()
        {
            UnityPlayerAuthenticationConfig config = ScriptableObject.CreateInstance<UnityPlayerAuthenticationConfig>();
            try
            {
                SerializedObject serialized = new SerializedObject(config);
                Assert.That(serialized.FindProperty("environmentName"), Is.Not.Null);
                Assert.That(serialized.FindProperty("projectId"), Is.Null);
                Assert.That(serialized.FindProperty("environmentId"), Is.Null);
                Assert.That(serialized.FindProperty("playerAccountsClientId"), Is.Null);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void Validate_WhenMissingConfig_ReturnsReason() =>
            Assert.That(PlayerAccountConfigurationValidator.Validate(null, null, Project), Is.Not.Empty);
    }
}
