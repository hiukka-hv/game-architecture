using System.Collections.Generic;

namespace UnityArchitect.Systems.Input
{
    /// <summary>Owns input maps and actions, and arbitrates enabling and suspension.</summary>
    public interface IInputService
    {
        IReadOnlyList<IInputMap> Maps { get; }

        bool IsSuspended { get; }

        bool ContainsMap(
            string mapId);

        bool TryGetMap(
            string mapId,
            out IInputMap map);

        IInputMap GetMap(
            string mapId);

        /// <summary>
        /// Acquires one owner for an input map. The map remains enabled until
        /// every active handle and explicit EnableMap request has been
        /// released.
        /// </summary>
        IInputMapHandle AcquireMap(
            string mapId);

        /// <summary>
        /// Temporarily disables every map without discarding map ownership.
        /// Owned maps are restored after the last suspension handle is
        /// disposed.
        /// </summary>
        IInputSuspensionHandle AcquireSuspension();

        void EnableMap(
            string mapId);

        void DisableMap(
            string mapId);

        void DisableAll();
    }
}
