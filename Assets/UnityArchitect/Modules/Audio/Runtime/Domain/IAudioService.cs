using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Audio
{
    /// <summary>Plays music and sound effects and controls their volume.</summary>
    public interface IAudioService
    {
        /// <summary>
        /// The key of the music that is playing, or null when none is. A track asked for by PlayMusicAsync is named
        /// here only once it has loaded and started, so do not decide a stop by this key: use
        /// StopMusicAsync(string, ...) instead.
        /// </summary>
        string CurrentMusicKey { get; }

        /// <summary>
        /// Starts a track. When the same key is already playing, the track keeps playing and only the volume and
        /// loop options are updated; the fade duration is ignored.
        /// </summary>
        Task PlayMusicAsync(string key, MusicPlayOptions options = null, CancellationToken cancellationToken = default);

        /// <summary>Stops whatever music is playing when the stop runs, after any play asked for before it.</summary>
        Task StopMusicAsync(float fadeDuration = 0f, CancellationToken cancellationToken = default);

        /// <summary>
        /// Stops the music only if <paramref name="key"/> is still the track when the stop runs. Music calls run in
        /// order, so a track asked for before this call and still loading is left playing.
        /// </summary>
        Task StopMusicAsync(string key, float fadeDuration = 0f, CancellationToken cancellationToken = default);

        Task PlaySfxAsync(string key, SfxPlayOptions options = null, CancellationToken cancellationToken = default);

        float GetVolume(AudioChannel channel);

        void SetVolume(AudioChannel channel, float volume);

        bool IsMuted(AudioChannel channel);

        void SetMuted(AudioChannel channel, bool muted);
    }
}
