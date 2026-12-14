using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Advertising
{
    /// <summary>
    /// A held presentation guard. Releasing twice must be harmless.
    /// </summary>
    public interface IAdvertisingPresentationLease
    {
        /// <summary>Resumes what the guard paused.</summary>
        Task ReleaseAsync(CancellationToken cancellationToken = default);
    }
}
