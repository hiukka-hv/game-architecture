using System;

namespace UnityArchitect.Systems.Audio
{
    /// <summary>Options for starting a music track.</summary>
    public sealed class MusicPlayOptions
    {
        public float Volume { get; }
        public float FadeDuration { get; }
        public bool Loop { get; }

        public MusicPlayOptions(float volume = 1f, float fadeDuration = 0f, bool loop = true)
        {
            AudioOptionValidation.ValidateVolume(volume);
            AudioOptionValidation.ValidateFadeDuration(fadeDuration);

            Volume = volume;
            FadeDuration = fadeDuration;
            Loop = loop;
        }
    }

    internal static class AudioOptionValidation
    {
        public const float MaxPitch = 3f;

        public static void ValidateVolume(float volume)
        {
            if (float.IsNaN(volume) ||
                float.IsInfinity(volume) ||
                volume < 0f ||
                volume > 1f)
            {
                throw new ArgumentOutOfRangeException(nameof(volume), volume, "Volume must be between 0 and 1.");
            }
        }

        public static void ValidatePitch(float pitch)
        {
            if (float.IsNaN(pitch) || pitch <= 0f || pitch > MaxPitch)
            {
                throw new ArgumentOutOfRangeException(nameof(pitch), pitch,
                    $"Pitch must be above 0 and at most {MaxPitch}.");
            }
        }

        public static void ValidateFadeDuration(float fadeDuration)
        {
            if (float.IsNaN(fadeDuration) ||
                float.IsInfinity(fadeDuration) ||
                fadeDuration < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(fadeDuration), fadeDuration, "Fade duration cannot be negative.");
            }
        }
    }
}
