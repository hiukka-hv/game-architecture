using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Authentication
{
    /// <summary>
    /// Optional authority capability. Restores only an existing session without creating an account,
    /// opening provider UI, or granting permission to replace/upload player progress.
    /// Calls share the authentication owner's command and cancellation lifetime.
    /// </summary>
    public interface IPlayerAuthenticationSessionRestorer
    {
        Task<PlayerAuthenticationResult> RestoreSessionAsync(CancellationToken cancellationToken = default);
    }
}
