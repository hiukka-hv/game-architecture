using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;

namespace UnityArchitect.Systems.Tutorial
{
    /// <summary>
    /// Registers <see cref="ITutorialService"/>. The application supplies <see cref="ITutorialProgressStore"/>;
    /// without one tutorials are not remembered between sessions.
    /// </summary>
    public sealed class TutorialModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies = Array.Empty<Type>();

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddSingleton<TutorialService>(provider => new TutorialService(
                provider.GetService<ITutorialProgressStore>() ?? new TransientTutorialProgressStore()));
            services.AddSingleton<ITutorialService>(provider => provider.GetRequiredService<TutorialService>());
        }
    }
}
