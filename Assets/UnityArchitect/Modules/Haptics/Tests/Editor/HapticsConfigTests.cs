using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityArchitect.Systems.Haptics;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Haptics.Tests
{
    /// <summary>The Android pulse of every pattern: package defaults, a game's overrides and invalid configs.</summary>
    public sealed class HapticsConfigTests
    {
        private HapticsConfig _config;

        [SetUp]
        public void SetUp() => _config = ScriptableObject.CreateInstance<HapticsConfig>();

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(_config);

        [Test]
        public void Defaults_GiveEveryPatternItsOwnPulse_LightShorterAndSofterThanHeavy()
        {
            HapticPulse[] pulses = _config.CreatePulses();

            Assert.That(pulses, Has.Length.EqualTo(Enum.GetValues(typeof(HapticPattern)).Length));
            for (int i = 0; i < pulses.Length; i++)
            {
                Assert.That(pulses[i].Pattern, Is.EqualTo((HapticPattern)i));
            }

            HapticPulse light = pulses[(int)HapticPattern.Light];
            HapticPulse heavy = pulses[(int)HapticPattern.Heavy];
            Assert.That(light.DurationMs, Is.LessThan(heavy.DurationMs));
            Assert.That(light.Amplitude, Is.LessThan(heavy.Amplitude));
        }

        [Test]
        public void ConfiguredPulse_ReplacesThatPatternOnly_MissingPatternsKeepTheDefault()
        {
            int heavyDefault = _config.CreatePulses()[(int)HapticPattern.Heavy].DurationMs;
            SetPulses(new HapticPulse(HapticPattern.Selection, 5, 20));

            HapticPulse[] pulses = _config.CreatePulses();

            Assert.That(pulses[(int)HapticPattern.Selection].DurationMs, Is.EqualTo(5));
            Assert.That(pulses[(int)HapticPattern.Selection].Amplitude, Is.EqualTo(20));
            Assert.That(pulses[(int)HapticPattern.Heavy].DurationMs, Is.EqualTo(heavyDefault));
        }

        [Test]
        public void InvalidPulses_AreRejected()
        {
            SetPulses(new HapticPulse(HapticPattern.Light, 0, 50));
            Assert.Throws<ArgumentOutOfRangeException>(() => _config.Validate());

            SetPulses(new HapticPulse(HapticPattern.Light, 10, 256));
            Assert.Throws<ArgumentOutOfRangeException>(() => _config.Validate());

            SetPulses(new HapticPulse(HapticPattern.Light, 10, 50), new HapticPulse(HapticPattern.Light, 20, 60));
            Assert.Throws<InvalidOperationException>(() => _config.Validate());

            SetPulses(new HapticPulse[] { null });
            Assert.Throws<InvalidOperationException>(() => _config.Validate());
        }

        private void SetPulses(params HapticPulse[] pulses) => typeof(HapticsConfig)
            .GetField("androidPulses", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(_config, new List<HapticPulse>(pulses));
    }
}
