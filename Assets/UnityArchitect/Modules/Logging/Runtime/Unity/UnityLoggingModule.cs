using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Systems.Logging;

namespace UnityArchitect.Platforms.Unity.Logging
{
    public sealed class UnityLoggingModule : IModule
    {
        private static readonly IReadOnlyList<Type> EmptyDependencies =
            Array.Empty<Type>();

        private readonly LogConfig _config;

        public UnityLoggingModule()
        {
        }

        public UnityLoggingModule(
            LogConfig config)
        {
            _config = config;
        }

        public IReadOnlyList<Type> Dependencies =>
            EmptyDependencies;

        public void ConfigureServices(
            ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddSingleton<ILogService>(
                new UnityLogger(_config));
        }
    }
}
