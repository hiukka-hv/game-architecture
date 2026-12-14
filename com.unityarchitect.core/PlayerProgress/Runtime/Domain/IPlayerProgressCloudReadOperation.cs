using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.PlayerProgress
{
    /// <summary>A single read attempt and its lifetime, bound to one immutable account identity.</summary>
    public interface IPlayerProgressCloudReadOperation
    {
        PlayerProgressProfile Profile { get; }

        /// <summary>
        /// Recheck immediately before consuming a result on the account-transition owner's thread.
        /// A successful read is historical evidence, not permission to commit after an account change.
        /// </summary>
        bool IsCurrent { get; }

        /// <summary>
        /// May be called once. Cancellation returns only after underlying work settles.
        /// Read completion retains the operation until CloseAsync, including for a failed read.
        /// </summary>
        Task<PlayerProgressCloudReadResult> ReadAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Immediately invalidates this operation and prevents new reads; waits for an existing read to settle.
        /// Does not forcibly terminate transport. Safe to repeat; does not require the adapter's owning thread.
        /// </summary>
        Task CloseAsync();
    }
}
