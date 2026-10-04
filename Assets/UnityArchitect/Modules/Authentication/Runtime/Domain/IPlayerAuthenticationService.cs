using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Authentication
{
    /// <summary>
    /// Replace one service in composition; add sign-in providers within the selected authority.
    /// The caller owns progress saving/draining before identity changes. No operation loads or saves progress.
    /// Calls and session capture use the implementation's owning thread.
    /// </summary>
    public interface IPlayerAuthenticationService
    {
        IReadOnlyList<string> ProviderIds { get; }
        PlayerAuthenticationSession CurrentSession { get; }
        bool IsBusy { get; }
        bool RequiresRecovery { get; }

        /// <summary>
        /// Requires sign-out before changing an existing account. Cancellation may return CleanupPending;
        /// that outcome retains ownership and blocks a new command until the underlying SDK settles.
        /// </summary>
        Task<PlayerAuthenticationResult> SignInAsync(string providerId, CancellationToken cancellationToken = default);

        /// <summary>Clears local authentication credentials; does not promise browser cookie removal.</summary>
        Task<PlayerAuthenticationResult> SignOutAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Permanently stops commands, cancels caller intent and waits for owned work before cleanup.
        /// May remain pending for an SDK without cancellation; failure must not be treated as completed cleanup.
        /// A resumable implementation retains validated credentials on close; SignOut clears them.
        /// Borrowed dependencies must remain alive until completion.
        /// </summary>
        Task CloseAsync();
    }
}
