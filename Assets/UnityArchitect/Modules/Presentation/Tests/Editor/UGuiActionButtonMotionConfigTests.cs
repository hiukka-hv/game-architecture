using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests
{
    public sealed class UGuiActionButtonMotionConfigTests
    {
        private UGuiActionButtonMotionConfig _config;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<
                UGuiActionButtonMotionConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_config);
        }

        [Test]
        public void Validate_WhenDefaultsAreUsed_Succeeds()
        {
            Assert.DoesNotThrow(_config.Validate);
            Assert.That(_config.PressedScale, Is.LessThan(1f));
            Assert.That(
                _config.ReleaseOvershootScale,
                Is.GreaterThanOrEqualTo(1f));
            Assert.That(_config.BusyBrightness, Is.InRange(0f, 1f));
        }

        [Test]
        public void Validate_WhenDurationIsZero_ThrowsActionableError()
        {
            SerializedObject serialized = new SerializedObject(_config);
            serialized.FindProperty("transitionDuration").floatValue = 0f;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(_config.Validate);

            Assert.That(
                exception.Message,
                Does.Contain("transitionDuration"));
            Assert.That(exception.Message, Does.Contain("positive"));
        }

        [Test]
        public void Validate_WhenBusyBrightnessIsNotFinite_ThrowsActionableError()
        {
            SerializedObject serialized = new SerializedObject(_config);
            serialized.FindProperty("busyBrightness").floatValue = float.NaN;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(_config.Validate);

            Assert.That(exception.Message, Does.Contain("busyBrightness"));
            Assert.That(exception.Message, Does.Contain("finite"));
        }
    }
}
