using System.Collections.Generic;

namespace UnityArchitect.Systems.Input
{
    public interface IInputService
    {
        IReadOnlyList<IInputMap> Maps { get; }

        bool ContainsMap(
            string mapId);

        IInputMap GetMap(
            string mapId);

        void EnableMap(
            string mapId);

        void DisableMap(
            string mapId);

        void DisableAll();
    }
}