using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Audio
{
    /// <summary>Keeps frequently played SFX clips loaded so playback never reloads them.</summary>
    /// <remarks>
    /// Without a resident clip each <see cref="IAudioService.PlaySfxAsync"/> loads
    /// and releases its clip, which can unload and reload the clip's bundle on
    /// every play (asset churn). Preload short, frequent sounds such as UI
    /// feedback while a loading screen is visible. Preload is idempotent for an
    /// already resident key, not a per-caller ownership claim. Releasing a key
    /// removes it from the bank; existing playback leases retain that resource
    /// until their cleanup. A later preload owns a separate entry. Resident clips
    /// are intentionally kept on a low-memory warning for immediate feedback.
    /// </remarks>
    public interface IAudioSfxBank
    {
        /// <remarks>
        /// Cancellation before commit prevents a new entry from becoming resident.
        /// Successful commit transfers ownership to the bank; subsequent caller
        /// cancellation does not revoke that ownership.
        /// </remarks>
        Task PreloadSfxAsync(
            string key,
            CancellationToken cancellationToken = default);

        void ReleasePreloadedSfx(string key);
    }
}
