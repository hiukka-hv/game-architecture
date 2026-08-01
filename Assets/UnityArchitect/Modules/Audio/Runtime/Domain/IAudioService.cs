using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Audio
{
    public interface IAudioService
    {
        Task PlayMusicAsync(
            string key,
            AudioPlayOptions options = null,
            CancellationToken cancellationToken = default);

        Task StopMusicAsync(
            float fadeDuration = 0f,
            CancellationToken cancellationToken = default);

        Task PlaySfxAsync(
            string key,
            AudioPlayOptions options = null,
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