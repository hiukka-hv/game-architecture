using System.Collections.Generic;

namespace UnityArchitect.Systems.Startup
{
    internal sealed class GameStartupService :
        StartupServiceBase,
        IGameStartupService
    {
        public GameStartupService(
            IReadOnlyList<IStartupTask> tasks)
            : base(tasks)
        {
        }
    }
}