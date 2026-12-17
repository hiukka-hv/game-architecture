using System;
using UnityEngine;
using UnityArchitect.Systems.Haptics;

namespace UnityArchitect.Platforms.Unity.Haptics
{
    /// <summary>
    /// How long and how strong one pattern vibrates on Android. iOS plays the system feedback of the pattern
    /// instead. A plain serialized value: read on the main thread by the provider.
    /// </summary>
    [Serializable]
    public sealed class HapticPulse
    {
        public const int MinimumDurationMs = 1;
        public const int MaximumDurationMs = 1000;
        public const int MaximumAmplitude = 255;

        [SerializeField] private HapticPattern pattern;

        [Range(MinimumDurationMs, MaximumDurationMs)]
        [Tooltip("Vibration time in milliseconds. Shorter feels lighter on every Android device.")]
        [SerializeField] private int durationMs;

        [Range(1, MaximumAmplitude)]
        [Tooltip("Strength from 1 to 255 on Android 8 and newer devices that control it; others ignore it.")]
        [SerializeField] private int amplitude;

        public HapticPulse(HapticPattern pattern, int durationMs, int amplitude)
        {
            this.pattern = pattern;
            this.durationMs = durationMs;
            this.amplitude = amplitude;
        }

        public HapticPattern Pattern => pattern;
        public int DurationMs => durationMs;
        public int Amplitude => amplitude;

        public void Validate()
        {
            if (!Enum.IsDefined(typeof(HapticPattern), pattern))
            {
                throw new ArgumentOutOfRangeException(nameof(pattern), pattern, "Unsupported haptic pattern.");
            }

            if (durationMs < MinimumDurationMs || durationMs > MaximumDurationMs)
            {
                throw new ArgumentOutOfRangeException(nameof(durationMs), durationMs,
                    $"Haptic pulse duration must be between {MinimumDurationMs} and {MaximumDurationMs} ms.");
            }

            if (amplitude < 1 || amplitude > MaximumAmplitude)
            {
                throw new ArgumentOutOfRangeException(nameof(amplitude), amplitude,
                    $"Haptic pulse amplitude must be between 1 and {MaximumAmplitude}.");
            }
        }
    }
}
