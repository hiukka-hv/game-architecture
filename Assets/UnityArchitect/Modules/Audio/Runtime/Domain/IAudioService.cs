using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Audio
{
    /// <summary>Plays music and sound effects and controls their volume.</summary>
    public interface IAudioService
    {
        /// <summary>The key of the music that is playing or starting, or null when none is.</summary>
        string CurrentMusicKey { get; }

        /// <summary>
        /// Starts a track. When the same key is already playing, the track keeps playing and only the volume and
        /// loop options are updated; the fade duration is ignored.
        /// </summary>
        Task PlayMusicAsync(string key, MusicPlayOptions options = null, CancellationToken cancellationToken = default);

        Task StopMusicAsync(float fadeDuration = 0f, CancellationToken cancellationToken = default);

        Task PlaySfxAsync(string key, SfxPlayOptions options = null, CancellationToken cancellationToken = default);

        float GetVolume(AudioChannel channel);

        void SetVolume(AudioChannel channel, float volume);

        bool IsMuted(AudioChannel channel);

        void SetMuted(AudioChannel channel, bool muted);
    }
}
