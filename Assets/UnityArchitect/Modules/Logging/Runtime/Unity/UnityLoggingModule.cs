using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityArchitect.Core.Async;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Systems.Logging;
using UnityEngine;

[assembly: InternalsVisibleTo("UnityArchitect.Platforms.Unity.Logging.Tests")]

namespace UnityArchitect.Platforms.Unity.Logging
{
    public sealed class UnityLoggingModule : IModule
    {
        private static readonly IReadOnlyList<Type> EmptyDependencies =
            Array.Empty<Type>();

        private readonly LogConfig _config;
        private readonly bool _applyReleaseMinimum = true;

        public UnityLoggingModule()
        {
        }

        public UnityLoggingModule(LogConfig config)
        {
            _config = config;
        }

        /// <param name="applyReleaseMinimum">False lets a test (Sandbox) build on a device use the level switches
        /// only, as the Editor and development builds do; the config's release minimum level is then ignored.</param>
        public UnityLoggingModule(LogConfig config, bool applyReleaseMinimum)
        {
            _config = config;
            _applyReleaseMinimum = applyReleaseMinimum;
        }

        public IReadOnlyList<Type> Dependencies =>
            EmptyDependencies;

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            if (!Debug.isDebugBuild)
            {
                ApplyReleaseStackTraces();
            }

            ILogService logging = new UnityLogger(_config, _applyReleaseMinimum);
            services.AddSingleton<ILogService>(logging);
            // Building an application outside play, as tests and Editor validation do, must not redirect a global.
            if (Application.isPlaying)
            {
                ReportObserverFailuresTo(logging.ForSource("Events"));
                Application.quitting -= ReleaseObserverReporter;
                Application.quitting += ReleaseObserverReporter;
            }
        }

        // Replaces the console reporter set at startup. The logger holds no resources, so it stays valid after the
        // application is disposed. A configuration that disables errors must not hide these failures.
        internal static void ReportObserverFailuresTo(ILogService logging)
        {
            SafeEventInvoker.DefaultErrorReporter = exception =>
            {
                if (logging.IsEnabled(LogLevel.Error))
                {
                    logging.Error("An event observer failed.", exception);
                    return;
                }

                Debug.LogException(exception);
            };
        }

        private static void ReleaseObserverReporter()
        {
            Application.quitting -= ReleaseObserverReporter;
            SafeEventInvoker.DefaultErrorReporter = null;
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
