using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Threading
{
    public sealed class UnityMainThreadModule : IModule
    {
        private static readonly IReadOnlyList<Type> EmptyDependencies =
            Array.Empty<Type>();

        public IReadOnlyList<Type> Dependencies =>
            EmptyDependencies;

        public void ConfigureServices(
            ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            UnityMainThreadDispatcher dispatcher =
                new UnityMainThreadDispatcher();

            services.AddSingleton<IMainThreadDispatcher>(
                dispatcher);
        }
    }
}
