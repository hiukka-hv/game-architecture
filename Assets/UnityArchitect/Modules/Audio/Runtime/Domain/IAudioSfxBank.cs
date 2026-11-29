using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Audio
{
    /// <summary>Keeps frequently played SFX clips loaded so playback never reloads them.</summary>
    /// <remarks>
    /// Without a resident clip each <see cref="IAudioService.PlaySfxAsync"/> loads
    /// and releases its clip, which can unload and reload the clip's bundle on
    /// every play (asset churn). Preload short, frequent sounds such as UI
    /// feedback while a loading screen is visible; release them when their owner
    /// ends. Resident clips are intentionally kept on a low-memory warning
    /// because they are small and needed for immediate feedback.
    /// </remarks>
    public interface IAudioSfxBank
    {
        Task PreloadSfxAsync(
            string key,
            CancellationToken cancellationToken = default);

        void ReleasePreloadedSfx(string key);
    }
}
