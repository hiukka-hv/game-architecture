using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Logging;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Threading
{
    public sealed class UnityMainThreadModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[] { typeof(UnityLoggingModule) };

        private readonly UnityMainThreadDispatcherOptions _options;

        public IReadOnlyList<Type> Dependencies =>
            ModuleDependencies;

        public UnityMainThreadModule()
            : this(UnityMainThreadDispatcherOptions.Default)
        {
        }

        public UnityMainThreadModule(
            UnityMainThreadDispatcherOptions options)
        {
            _options = options
                ?? throw new ArgumentNullException(nameof(options));
        }

        public void ConfigureServices(
            ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddSingleton<UnityMainThreadDispatcher>(
                provider => new UnityMainThreadDispatcher(
                    provider.GetRequiredService<ILogService>(),
                    _options));
            services.AddSingleton<IMainThreadDispatcher>(
                provider => provider.GetRequiredService<
                    UnityMainThreadDispatcher>());
        }
    }
}
