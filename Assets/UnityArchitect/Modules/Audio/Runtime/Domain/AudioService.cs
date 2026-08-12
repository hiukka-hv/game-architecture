using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Audio
{
    internal sealed class AudioService : IAudioService
    {
        private static readonly MusicPlayOptions DefaultMusicOptions =
            new MusicPlayOptions();

        private static readonly SfxPlayOptions DefaultSfxOptions =
            new SfxPlayOptions();

        private readonly IAudioBackend _backend;

        public AudioService(
            IAudioBackend backend)
        {
            _backend = backend
                ?? throw new ArgumentNullException(nameof(backend));
        }

        public Task PlayMusicAsync(
            string key,
            MusicPlayOptions options = null,
            CancellationToken cancellationToken = default)
        {
            ValidateKey(key);

            MusicPlayOptions resolvedOptions =
                options ?? DefaultMusicOptions;

            return _backend.PlayMusicAsync(
                key,
                resolvedOptions,
                cancellationToken);
        }

        public Task StopMusicAsync(
            float fadeDuration = 0f,
            CancellationToken cancellationToken = default)
        {
            ValidateFadeDuration(fadeDuration);

            return _backend.StopMusicAsync(
                fadeDuration,
                cancellationToken);
        }

        public Task PlaySfxAsync(
            string key,
            SfxPlayOptions options = null,
            CancellationToken cancellationToken = default)
        {
            ValidateKey(key);

            SfxPlayOptions resolvedOptions =
                options ?? DefaultSfxOptions;

            return _backend.PlaySfxAsync(
                key,
                resolvedOptions,
                cancellationToken);
        }

        public float GetVolume(
            AudioChannel channel)
        {
            ValidateChannel(channel);

            return _backend.GetVolume(channel);
        }

        public void SetVolume(
            AudioChannel channel,
            float volume)
        {
            ValidateChannel(channel);
            ValidateVolume(volume);

            _backend.SetVolume(
                channel,
                volume);
        }

        public bool IsMuted(
            AudioChannel channel)
        {
            ValidateChannel(channel);

            return _backend.IsMuted(channel);
        }

        public void SetMuted(
            AudioChannel channel,
            bool muted)
        {
            ValidateChannel(channel);

            _backend.SetMuted(
                channel,
                muted);
        }

        private static void ValidateKey(
            string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException(
                    "Audio key cannot be null or whitespace.",
                    nameof(key));
            }
        }

        private static void ValidateVolume(
            float volume)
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

        private static void ValidateFadeDuration(
            float fadeDuration)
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

        private static void ValidateChannel(
            AudioChannel channel)
        {
            if (!Enum.IsDefined(
                    typeof(AudioChannel),
                    channel))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(channel),
                    channel,
                    "Unsupported audio channel.");
            }
        }
    }
}
