using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Authentication
{
    /// <summary>Acquires external credentials without choosing a cloud or authentication authority.</summary>
    public interface IPlayerLoginProvider
    {
        string Id { get; }
        bool HasPendingWork { get; }
        bool RequiresRecovery { get; }
        // Caller owns and disposes the returned credential. Cancellation does not imply SDK settlement.
        Task<PlayerLoginCredential> SignInAsync(CancellationToken cancellationToken);
        Task SignOutAsync();
        Task CloseAsync();
    }
}
