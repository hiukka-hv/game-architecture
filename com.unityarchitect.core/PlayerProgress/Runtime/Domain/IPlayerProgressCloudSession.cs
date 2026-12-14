using System.Threading.Tasks;

namespace UnityArchitect.Systems.PlayerProgress
{
    /// <summary>
    /// A replaceable cloud reader bound to its authentication authority and storage scope.
    /// Lifecycle calls run on the adapter's owning thread. The composition owner keeps its dependencies alive
    /// until CloseAsync completes. This contract neither signs in nor writes progress.
    /// </summary>
    public interface IPlayerProgressCloudSession
    {
        /// <summary>False means no usable session. Every captured operation must eventually be closed.</summary>
        bool TryCapture(out IPlayerProgressCloudReadOperation operation);

        /// <summary>
        /// Invalidates captured work and blocks capture. Waits for all operations to close and settle;
        /// callers must close their operations before awaiting this drain. Does not change authentication.
        /// </summary>
        Task StopAndDrainAsync();

        /// <summary>Only valid after a completed stop/drain, before permanent close.</summary>
        void Resume();

        /// <summary>Permanently stops capture and releases owned resources after all operations close.</summary>
        Task CloseAsync();
    }
}
