using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Core.Modules
{
    /// <summary>
    /// A unit of composition that declares the modules it depends on and registers its services.
    /// </summary>
    /// <remarks>
    /// <see cref="Dependencies"/> is read once when the module collection is built; it decides
    /// configuration order, never hierarchy or registration order.
    /// </remarks>
    public interface IModule
    {
        IReadOnlyList<Type> Dependencies { get; }

        void ConfigureServices(
            ServiceCollection services);
    }
}
