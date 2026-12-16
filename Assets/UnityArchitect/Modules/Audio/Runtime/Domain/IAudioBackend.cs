using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Audio
{
    /// <summary>Platform backend that plays music and sound effects for the audio service.</summary>
    public interface IAudioBackend
    {
        string CurrentMusicKey { get; }

        Task PlayMusicAsync(string key, MusicPlayOptions options, CancellationToken cancellationToken = default);

        Task StopMusicAsync(float fadeDuration, CancellationToken cancellationToken = default);

        /// <summary>Stops the music only if <paramref name="key"/> is still the track when the stop runs.</summary>
        Task StopMusicAsync(string key, float fadeDuration, CancellationToken cancellationToken = default);

        Task PlaySfxAsync(string key, SfxPlayOptions options, CancellationToken cancellationToken = default);

        float GetVolume(AudioChannel channel);

        void SetVolume(AudioChannel channel, float volume);

        bool IsMuted(AudioChannel channel);

        void SetMuted(AudioChannel channel, bool muted);
    }
}
