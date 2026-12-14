using System.Collections.Generic;

namespace UnityArchitect.Systems.Input
{
    /// <summary>Platform input backend that supplies the maps and actions the input service manages.</summary>
    public interface IInputSource
    {
        IReadOnlyList<IInputMap> Maps { get; }
    }
}