using System.Collections.Generic;

namespace UnityArchitect.Systems.Input
{
    public interface IInputService
    {
        IReadOnlyList<IInputMap> Maps { get; }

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

        void EnableMap(
            string mapId);

        void DisableMap(
            string mapId);

        void DisableAll();
    }
}
