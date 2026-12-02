using System;

namespace UnityArchitect.GameFlow
{
    public interface IGameFlowProgress
    {
        event Action Changed;

        GameFlowDisplayProgressSnapshot GetDisplaySnapshot();

        GameFlowProgressSnapshot GetSnapshot();
    }
}
