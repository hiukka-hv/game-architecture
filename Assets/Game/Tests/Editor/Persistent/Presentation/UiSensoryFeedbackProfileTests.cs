using System;
using Game.Persistent;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Haptics;
using UnityArchitect.Systems.Presentation;

namespace Game.Tests.Persistent.Presentation
{
    public sealed class UiSensoryFeedbackProfileTests
    {
        private UiSensoryFeedbackProfile _profile;

        [SetUp]
        public void SetUp()
        {
            _profile =
                ScriptableObject.CreateInstance<UiSensoryFeedbackProfile>();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_profile);
        }

        [Test]
        public void Validate_WhenBindingIsComplete_ResolvesSemanticMapping()
        {
            ConfigureBinding(
                0,
                UiSensoryFeedbackCue.Confirm,
                "audio/ui/click",
                true,
                HapticPattern.Light);

            _profile.Validate();

            bool found = _profile.TryResolve(
                UiSensoryFeedbackCue.Confirm,
                out string audioAddress,
                out bool playHaptics,
                out HapticPattern hapticPattern);

            Assert.That(found, Is.True);
            Assert.That(_profile.BindingCount, Is.EqualTo(1));
            Assert.That(audioAddress, Is.EqualTo("audio/ui/click"));
            Assert.That(playHaptics, Is.True);
            Assert.That(hapticPattern, Is.EqualTo(HapticPattern.Light));
        }

        [Test]
        public void Validate_WhenCueIsDuplicated_ThrowsActionableError()
        {
            ConfigureBinding(
                0,
                UiSensoryFeedbackCue.Confirm,
                "audio/ui/click",
                false,
                HapticPattern.Selection);
            ConfigureBinding(
                1,
                UiSensoryFeedbackCue.Confirm,
                string.Empty,
                true,
                HapticPattern.Light);

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(_profile.Validate);

            Assert.That(exception.Message, Does.Contain("Confirm"));
            Assert.That(exception.Message, Does.Contain("more than once"));
        }

        [Test]
        public void Validate_WhenAudioAddressIsNotNormalized_ThrowsError()
        {
            ConfigureBinding(
                0,
                UiSensoryFeedbackCue.Confirm,
                "Audio\\UI\\Click",
                false,
                HapticPattern.Selection);

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(_profile.Validate);

            Assert.That(exception.Message, Does.Contain("lowercase"));
            Assert.That(exception.Message, Does.Contain("forward slashes"));
        }

        [Test]
        public void Validate_WhenBindingHasNoOutput_ThrowsActionableError()
        {
            ConfigureBinding(
                0,
                UiSensoryFeedbackCue.Warning,
                string.Empty,
                false,
                HapticPattern.Warning);

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(_profile.Validate);

            Assert.That(exception.Message, Does.Contain("audio"));
            Assert.That(exception.Message, Does.Contain("haptics"));
        }

        private void ConfigureBinding(
            int index,
            UiSensoryFeedbackCue cue,
            string audioAddress,
            bool playHaptics,
            HapticPattern hapticPattern)
        {
            SerializedObject serialized = new SerializedObject(_profile);
            SerializedProperty bindings =
                serialized.FindProperty("bindings");
            if (bindings.arraySize <= index)
            {
                bindings.arraySize = index + 1;
            }

            SerializedProperty binding =
                bindings.GetArrayElementAtIndex(index);
            binding.FindPropertyRelative("cue").enumValueIndex = (int)cue;
            binding.FindPropertyRelative("audioAddress").stringValue =
                audioAddress;
            binding.FindPropertyRelative("playHaptics").boolValue =
                playHaptics;
            binding.FindPropertyRelative("hapticPattern").enumValueIndex =
                (int)hapticPattern;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
