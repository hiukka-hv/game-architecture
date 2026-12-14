using System;
using Game.Configuration;
using Game.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Game.Bootstrap.Tests
{
    [NUnit.Framework.Property("UnityArchitect.NUnitContract", "ContextFree")]
    public sealed class GameRuntimeConfigBuildValidatorTests
    {
        [Test]
        public void FindStoreWarning_WhenAppBundleUsesSandbox_Warns()
        {
            GameRuntimeConfig config = CreateConfig(GameRuntimeMode.Sandbox);
            try
            {
                string warning = GameRuntimeConfigBuildValidator.FindStoreWarning(new[] { config }, true);

                Assert.That(warning, Does.Contain("Sandbox"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void FindStoreWarning_WhenApkUsesSandbox_IsEmpty()
        {
            GameRuntimeConfig config = CreateConfig(GameRuntimeMode.Sandbox);
            try
            {
                string warning = GameRuntimeConfigBuildValidator.FindStoreWarning(new[] { config }, false);

                Assert.That(warning, Is.Empty);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void FindStoreWarning_WhenAppBundleUsesProduction_IsEmpty()
        {
            GameRuntimeConfig config = CreateConfig(GameRuntimeMode.Production);
            try
            {
                string warning = GameRuntimeConfigBuildValidator.FindStoreWarning(new[] { config }, true);

                Assert.That(warning, Is.Empty);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void FindInvalidConfig_WhenConfigsAreMissing_Throws()
        {
            Assert.Throws<ArgumentNullException>(() =>
                GameRuntimeConfigBuildValidator.FindInvalidConfig(null));
        }

        private static GameRuntimeConfig CreateConfig(GameRuntimeMode mode)
        {
            GameRuntimeConfig config =
                ScriptableObject.CreateInstance<GameRuntimeConfig>();
            JsonUtility.FromJsonOverwrite(
                "{\"mode\":" + (int)mode + "}",
                config);
            return config;
        }
    }
}
