using System.Collections.Generic;

namespace UnityArchitect.Systems.Startup
{
    internal sealed class CoreStartupService :
        StartupServiceBase,
        ICoreStartupService
    {
        public CoreStartupService(
            IReadOnlyList<IStartupTask> tasks)
            : base(tasks)
        {
        }
    }
}