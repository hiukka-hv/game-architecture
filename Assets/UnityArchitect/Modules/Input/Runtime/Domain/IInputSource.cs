using System.Collections.Generic;

namespace UnityArchitect.Systems.Input
{
    public interface IInputSource
    {
        IReadOnlyList<IInputMap> Maps { get; }
    }
}