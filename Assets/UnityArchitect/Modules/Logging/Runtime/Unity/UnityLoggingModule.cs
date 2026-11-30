using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Systems.Logging;
using UnityEngine;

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

            if (!Debug.isDebugBuild)
            {
                ApplyReleaseStackTraces();
            }

            services.AddSingleton<ILogService>(
                new UnityLogger(_config));
        }

        // The stack trace option is one setting shared by the Editor Console and Player Settings, so release
        // players drop Log and Warning traces at runtime instead; Error, Assert and Exception keep theirs.
        internal static void ApplyReleaseStackTraces()
        {
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            Application.SetStackTraceLogType(LogType.Warning, StackTraceLogType.None);
        }
    }
}
