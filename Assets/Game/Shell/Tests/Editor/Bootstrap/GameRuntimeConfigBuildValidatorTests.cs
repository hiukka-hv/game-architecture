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
        public void Validate_WhenReleaseBuildUsesSandbox_ReturnsError()
        {
            GameRuntimeConfig config = CreateConfig(GameRuntimeMode.Sandbox);
            try
            {
                string error = GameRuntimeConfigBuildValidator.Validate(
                    new[] { config },
                    false);

                Assert.That(error, Does.Contain("Sandbox"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void Validate_WhenDevelopmentBuildUsesSandbox_Accepts()
        {
            GameRuntimeConfig config = CreateConfig(GameRuntimeMode.Sandbox);
            try
            {
                string error = GameRuntimeConfigBuildValidator.Validate(
                    new[] { config },
                    true);

                Assert.That(error, Is.Empty);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void Validate_WhenReleaseBuildUsesProduction_Accepts()
        {
            GameRuntimeConfig config = CreateConfig(GameRuntimeMode.Production);
            try
            {
                string error = GameRuntimeConfigBuildValidator.Validate(
                    new[] { config },
                    false);

                Assert.That(error, Is.Empty);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void Validate_WhenConfigsAreMissing_Throws()
        {
            Assert.Throws<ArgumentNullException>(() =>
                GameRuntimeConfigBuildValidator.Validate(null, false));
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
