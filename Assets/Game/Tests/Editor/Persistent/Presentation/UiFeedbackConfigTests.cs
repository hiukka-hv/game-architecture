using System;
using Game.Persistent;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Haptics;
using UnityArchitect.Systems.Presentation;

namespace Game.Tests.Persistent.Presentation
{
    public sealed class UiFeedbackConfigTests
    {
        private UiFeedbackConfig _config;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<UiFeedbackConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_config);
        }

        [Test]
        public void Validate_WhenBindingIsComplete_ResolvesSemanticMapping()
        {
            ConfigureBinding(
                0,
                UiFeedbackCue.Confirm,
                "audio/ui/click",
                true,
                HapticPattern.Light);

            _config.Validate();

            bool found = _config.TryResolve(
                UiFeedbackCue.Confirm,
                out string audioKey,
                out bool playHaptics,
                out HapticPattern hapticPattern);

            Assert.That(found, Is.True);
            Assert.That(_config.BindingCount, Is.EqualTo(1));
            Assert.That(audioKey, Is.EqualTo("audio/ui/click"));
            Assert.That(playHaptics, Is.True);
            Assert.That(hapticPattern, Is.EqualTo(HapticPattern.Light));
        }

        [Test]
        public void Validate_WhenCueIsDuplicated_ThrowsActionableError()
        {
            ConfigureBinding(
                0,
                UiFeedbackCue.Confirm,
                "audio/ui/click",
                false,
                HapticPattern.Selection);
            ConfigureBinding(
                1,
                UiFeedbackCue.Confirm,
                string.Empty,
                true,
                HapticPattern.Light);

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(_config.Validate);

            Assert.That(exception.Message, Does.Contain("Confirm"));
            Assert.That(exception.Message, Does.Contain("more than once"));
        }

        [Test]
        public void Validate_WhenAudioKeyIsNotNormalized_ThrowsActionableError()
        {
            ConfigureBinding(
                0,
                UiFeedbackCue.Confirm,
                "Audio\\UI\\Click",
                false,
                HapticPattern.Selection);

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(_config.Validate);

            Assert.That(exception.Message, Does.Contain("lowercase"));
            Assert.That(exception.Message, Does.Contain("forward slashes"));
        }

        [Test]
        public void Validate_WhenBindingHasNoOutput_ThrowsActionableError()
        {
            ConfigureBinding(
                0,
                UiFeedbackCue.Warning,
                string.Empty,
                false,
                HapticPattern.Warning);

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(_config.Validate);

            Assert.That(exception.Message, Does.Contain("audio"));
            Assert.That(exception.Message, Does.Contain("haptics"));
        }

        private void ConfigureBinding(
            int index,
            UiFeedbackCue cue,
            string audioKey,
            bool playHaptics,
            HapticPattern hapticPattern)
        {
            SerializedObject serialized = new SerializedObject(_config);
            SerializedProperty bindings =
                serialized.FindProperty("bindings");
            if (bindings.arraySize <= index)
            {
                bindings.arraySize = index + 1;
            }

            SerializedProperty binding =
                bindings.GetArrayElementAtIndex(index);
            binding.FindPropertyRelative("cue").enumValueIndex = (int)cue;
            binding.FindPropertyRelative("audioKey").stringValue =
                audioKey;
            binding.FindPropertyRelative("playHaptics").boolValue =
                playHaptics;
            binding.FindPropertyRelative("hapticPattern").enumValueIndex =
                (int)hapticPattern;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
