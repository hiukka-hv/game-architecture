using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Systems.Haptics;

namespace UnityArchitect.Platforms.Unity.Haptics
{
    /// <summary>ScriptableObject holding haptics settings; creates the runtime options and the Android pulses.</summary>
    [CreateAssetMenu(fileName = "HapticsConfig", menuName = "Unity Architect/Haptics/Config")]
    public sealed class HapticsConfig : ScriptableObject
    {
        [SerializeField]
        private bool enabledByDefault = true;

        [Range(0f, HapticsOptions.MaximumIntervalSeconds)]
        [SerializeField]
        [Tooltip("Minimum time between accepted vibration requests. " + "Use zero only when the caller owns request coalescing.")]
        private float minimumIntervalSeconds = HapticsOptions.DefaultMinimumIntervalSeconds;

        [SerializeField]
        [Tooltip("Android vibration per pattern. A pattern missing here uses the package default.")]
        private List<HapticPulse> androidPulses = DefaultPulses();

        public bool EnabledByDefault => enabledByDefault;
        public float MinimumIntervalSeconds => minimumIntervalSeconds;

        public HapticsOptions CreateOptions()
        {
            return new HapticsOptions(enabledByDefault, minimumIntervalSeconds);
        }

        /// <summary>One pulse per pattern, indexed by the pattern's value: the configured one, else the default.</summary>
        public HapticPulse[] CreatePulses()
        {
            HapticPulse[] pulses = DefaultPulses().ToArray();
            var seen = new HashSet<HapticPattern>();
            foreach (HapticPulse pulse in androidPulses ?? new List<HapticPulse>())
            {
                if (pulse == null)
                {
                    throw new InvalidOperationException("Haptics config has an empty Android pulse.");
                }

                pulse.Validate();
                if (!seen.Add(pulse.Pattern))
                {
                    throw new InvalidOperationException($"Haptics config sets the pattern {pulse.Pattern} twice.");
                }

                pulses[(int)pulse.Pattern] = pulse;
            }

            return pulses;
        }

        public void Validate()
        {
            _ = CreateOptions();
            _ = CreatePulses();
        }

        // Short and soft for UI ticks, longer and stronger for results; a game tunes them in its own config.
        private static List<HapticPulse> DefaultPulses()
        {
            return new List<HapticPulse>
            {
                new HapticPulse(HapticPattern.Selection, 10, 40),
                new HapticPulse(HapticPattern.Light, 15, 70),
                new HapticPulse(HapticPattern.Medium, 25, 130),
                new HapticPulse(HapticPattern.Heavy, 40, 220),
                new HapticPulse(HapticPattern.Success, 30, 150),
                new HapticPulse(HapticPattern.Warning, 40, 180),
                new HapticPulse(HapticPattern.Error, 60, 255),
            };
        }
    }
}
