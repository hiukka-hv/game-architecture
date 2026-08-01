using System;

namespace UnityArchitect.Systems.Audio
{
    public sealed class AudioPlayOptions
    {
        public float Volume { get; }

        public float FadeDuration { get; }

        public bool Loop { get; }

        public AudioPlayOptions(
            float volume = 1f,
            float fadeDuration = 0f,
            bool loop = false)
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

            if (float.IsNaN(fadeDuration) ||
                float.IsInfinity(fadeDuration) ||
                fadeDuration < 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(fadeDuration),
                    fadeDuration,
                    "Fade duration cannot be negative.");
            }

            Volume = volume;
            FadeDuration = fadeDuration;
            Loop = loop;
        }
    }
}
