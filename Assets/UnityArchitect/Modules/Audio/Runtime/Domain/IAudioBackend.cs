using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Audio
{
    public interface IAudioBackend
    {
        Task PlayMusicAsync(
            string key,
            AudioPlayOptions options,
            CancellationToken cancellationToken = default);

        Task StopMusicAsync(
            float fadeDuration,
            CancellationToken cancellationToken = default);

        Task PlaySfxAsync(
            string key,
            AudioPlayOptions options,
            CancellationToken cancellationToken = default);

        float GetVolume(
            AudioChannel channel);

        void SetVolume(
            AudioChannel channel,
            float volume);

        bool IsMuted(
            AudioChannel channel);

        void SetMuted(
            AudioChannel channel,
            bool muted);
    }
}