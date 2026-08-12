using System;

namespace UnityArchitect.Systems.Audio
{
    public sealed class MusicPlayOptions
    {
        public float Volume { get; }
        public float FadeDuration { get; }
        public bool Loop { get; }

        public MusicPlayOptions(
            float volume = 1f,
            float fadeDuration = 0f,
            bool loop = true)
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
        public static void ValidateVolume(float volume)
        {
            if (float.IsNaN(volume) ||
                float.IsInfinity(volume) ||
                volume < 0f ||
                volume > 1f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(volume),
                    volume,
                    "Volume must be between 0 and 1.");
            }
        }

        public static void ValidateFadeDuration(float fadeDuration)
        {
            if (float.IsNaN(fadeDuration) ||
                float.IsInfinity(fadeDuration) ||
                fadeDuration < 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(fadeDuration),
                    fadeDuration,
                    "Fade duration cannot be negative.");
            }
        }
    }
}
