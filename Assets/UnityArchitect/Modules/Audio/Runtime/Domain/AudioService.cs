using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Audio
{
    internal sealed class AudioService : IAudioService
    {
        private static readonly MusicPlayOptions DefaultMusicOptions = new MusicPlayOptions();
        private static readonly SfxPlayOptions DefaultSfxOptions = new SfxPlayOptions();

        private readonly IAudioBackend _backend;

        public AudioService(IAudioBackend backend)
        {
            _backend = backend ?? throw new ArgumentNullException(nameof(backend));
        }

        public string CurrentMusicKey => _backend.CurrentMusicKey;

        public Task PlayMusicAsync(string key, MusicPlayOptions options = null, CancellationToken cancellationToken = default)
        {
            ValidateKey(key);

            MusicPlayOptions resolvedOptions = options ?? DefaultMusicOptions;
            return _backend.PlayMusicAsync(key, resolvedOptions, cancellationToken);
        }

        public Task StopMusicAsync(float fadeDuration = 0f, CancellationToken cancellationToken = default)
        {
            AudioOptionValidation.ValidateFadeDuration(fadeDuration);
            return _backend.StopMusicAsync(fadeDuration, cancellationToken);
        }

        public Task StopMusicAsync(string key, float fadeDuration = 0f, CancellationToken cancellationToken = default)
        {
            ValidateKey(key);
            AudioOptionValidation.ValidateFadeDuration(fadeDuration);
            return _backend.StopMusicAsync(key, fadeDuration, cancellationToken);
        }

        public Task PlaySfxAsync(string key, SfxPlayOptions options = null, CancellationToken cancellationToken = default)
        {
            ValidateKey(key);

            SfxPlayOptions resolvedOptions = options ?? DefaultSfxOptions;
            return _backend.PlaySfxAsync(key, resolvedOptions, cancellationToken);
        }

        public float GetVolume(AudioChannel channel)
        {
            ValidateChannel(channel);
            return _backend.GetVolume(channel);
        }

        public void SetVolume(AudioChannel channel, float volume)
        {
            ValidateChannel(channel);
            AudioOptionValidation.ValidateVolume(volume);
            _backend.SetVolume(channel, volume);
        }

        public bool IsMuted(AudioChannel channel)
        {
            ValidateChannel(channel);
            return _backend.IsMuted(channel);
        }

        public void SetMuted(AudioChannel channel, bool muted)
        {
            ValidateChannel(channel);
            _backend.SetMuted(channel, muted);
        }

        private static void ValidateKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("Audio key cannot be null or whitespace.", nameof(key));
            }
        }

        private static void ValidateChannel(AudioChannel channel)
        {
            if (!Enum.IsDefined(typeof(AudioChannel), channel))
            {
                throw new ArgumentOutOfRangeException(nameof(channel), channel, "Unsupported audio channel.");
            }
        }
    }
}
