using System;
using Game.Configuration;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Logging;

namespace Game.Bootstrap.Tests
{
    public sealed class GameRuntimeConfigTests
    {
        [Test]
        public void CreateOptions_WhenLogConfigIsAbsent_AcceptsDefaults()
        {
            GameRuntimeConfig config = ScriptableObject.CreateInstance<GameRuntimeConfig>();
            try
            {
                Assert.That(config.LogConfig, Is.Null);
                Assert.DoesNotThrow(() => config.CreateOptions());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [TestCase(GameRuntimeMode.Production, true, true, false, false)]
        [TestCase(GameRuntimeMode.Production, false, true, false, false)]
        [TestCase(GameRuntimeMode.Sandbox, false, true, false, true)]
        [TestCase(GameRuntimeMode.Sandbox, true, false, true, false)]
        [TestCase(GameRuntimeMode.Sandbox, true, true, true, true)]
        [TestCase(GameRuntimeMode.Sandbox, false, false, false, false)]
        public void CreateOptions_WhenAssetChanges_PreservesCapturedPermissions(
            GameRuntimeMode mode,
            bool enableDebug,
            bool enableDiagnostics,
            bool expectedDebug,
            bool expectedDiagnostics)
        {
            GameRuntimeConfig config = ScriptableObject.CreateInstance<GameRuntimeConfig>();
            LogConfig logConfig = ScriptableObject.CreateInstance<LogConfig>();
            try
            {
                using (SerializedObject serialized = new SerializedObject(config))
                {
                    serialized.FindProperty("logConfig").objectReferenceValue = logConfig;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                JsonUtility.FromJsonOverwrite(
                    "{\"mode\":" + (int)mode + ",\"sandboxOptions\":{\"enableDebug\":" +
                    enableDebug.ToString().ToLowerInvariant() + ",\"enableDiagnostics\":" +
                    enableDiagnostics.ToString().ToLowerInvariant() + "}}", config);
                GameRuntimeOptions captured = config.CreateOptions();

                JsonUtility.FromJsonOverwrite("{\"mode\":0}", config);

                Assert.That(captured.Mode, Is.EqualTo(mode));
                Assert.That(captured.IsDebugEnabled, Is.EqualTo(expectedDebug));
                Assert.That(captured.IsDiagnosticsEnabled, Is.EqualTo(expectedDiagnostics));
                Assert.That(config.CreateOptions().IsDiagnosticsEnabled, Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
                UnityEngine.Object.DestroyImmediate(logConfig);
            }
        }

        [Test]
        public void CreateOptions_WhenModeIsInvalid_RejectsConfiguration()
        {
            GameRuntimeConfig config = ScriptableObject.CreateInstance<GameRuntimeConfig>();
            LogConfig logConfig = ScriptableObject.CreateInstance<LogConfig>();
            try
            {
                using (SerializedObject serialized = new SerializedObject(config))
                {
                    serialized.FindProperty("logConfig").objectReferenceValue = logConfig;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                JsonUtility.FromJsonOverwrite("{\"mode\":99}", config);
                Assert.Throws<ArgumentOutOfRangeException>(() => config.CreateOptions());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
                UnityEngine.Object.DestroyImmediate(logConfig);
            }
        }
    }
}
