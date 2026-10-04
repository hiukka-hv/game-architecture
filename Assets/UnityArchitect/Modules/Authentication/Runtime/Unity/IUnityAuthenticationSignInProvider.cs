using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;

namespace UnityArchitect.Platforms.Unity.Authentication
{
    /// <summary>
    /// Add a uniquely identified adapter to one UnityPlayerAuthenticationService. That service owns its lifetime
    /// exclusively. All entry points use the main thread. The supplied SDK is the service's borrowed authority.
    /// </summary>
    public interface IUnityAuthenticationSignInProvider
    {
        string Id { get; }
        bool HasPendingWork { get; }
        bool RequiresRecovery { get; }

        /// <summary>
        /// Includes provider outcome and UGS exchange. Complete only after underlying work settles, even on
        /// cancellation. If settlement cannot be proved, retain HasPendingWork and report RequiresRecovery.
        /// Never publish a canceled attempt or log/return credentials and raw provider exceptions.
        /// </summary>
        Task SignInAsync(IAuthenticationService authentication, CancellationToken cancellationToken);

        /// <summary>Clear this provider's local session only after its sign-in work settles.</summary>
        Task SignOutAsync();

        /// <summary>Permanently stop this adapter and release owned callbacks after settlement.</summary>
        Task CloseAsync();
    }
}
