using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Core.Modules
{
    public interface IModule
    {
        IReadOnlyList<Type> Dependencies { get; }

        void ConfigureServices(
            ServiceCollection services);
    }
}