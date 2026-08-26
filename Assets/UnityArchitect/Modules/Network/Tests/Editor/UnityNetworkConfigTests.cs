using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Network;

namespace UnityArchitect.Systems.Network.Tests
{
    public sealed class UnityNetworkConfigTests
    {
        [Test]
        public void BackendConfig_WhenEndpointIsValid_Validates()
        {
            UnityNetworkConfig config = ScriptableObject
                .CreateInstance<UnityNetworkConfig>();

            try
            {
                SerializedObject serialized = new SerializedObject(config);
                serialized.FindProperty("mode").enumValueIndex =
                    (int)UnityNetworkMode.BackendConnectivity;
                serialized.FindProperty("connectivityEndpoint").stringValue =
                    "https://connectivitycheck.gstatic.com/generate_204";
                serialized.ApplyModifiedPropertiesWithoutUndo();

                Assert.DoesNotThrow(config.Validate);
                Assert.That(
                    new UnityNetworkModule(config).Dependencies,
                    Is.Not.Empty);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void BackendConfig_WhenEndpointIsRelative_IsRejected()
        {
            UnityNetworkConfig config = ScriptableObject
                .CreateInstance<UnityNetworkConfig>();

            try
            {
                SerializedObject serialized = new SerializedObject(config);
                serialized.FindProperty("mode").enumValueIndex =
                    (int)UnityNetworkMode.BackendConnectivity;
                serialized.FindProperty("connectivityEndpoint").stringValue =
                    "relative/path";
                serialized.ApplyModifiedPropertiesWithoutUndo();

                Assert.That(
                    config.Validate,
                    Throws.InvalidOperationException);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }
    }
}
