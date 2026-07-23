using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Platforms.Unity.Logging;
using UnityArchitect.Systems.Logging;

namespace Game.Debugging
{
    internal sealed class LoggingDebugPageProvider : IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;

        public string Id => "logging";
        public string DisplayName => "Logs";
        public int Order => 60;

        public LoggingDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);
        }

        public DebugPage CreatePage()
        {
            DebugPageBuilder builder = new DebugPageBuilder(Id, DisplayName)
                .Header("Logging")
                .Value(
                    "ILogger Available",
                    () => (_services.TryGet<UnityArchitect.Systems.Logging.ILogger>() != null)
                        .ToString())
                .Value(
                    "Logging Enabled",
                    () => (_services.TryGet<LogConfig>()?.EnableAllLogs ?? true)
                        .ToString());

            foreach (LogLevel level in Enum.GetValues(typeof(LogLevel)))
            {
                LogLevel capturedLevel = level;
                builder
                    .Value(
                        $"{level} Enabled",
                        () => IsEnabled(capturedLevel).ToString())
                    .Button(
                        $"Emit {level}",
                        token =>
                        {
                            UnityArchitect.Systems.Logging.ILogger logger =
                                _services.TryGet<UnityArchitect.Systems.Logging.ILogger>();
                            string message = $"Debug Hub {capturedLevel} probe at {DateTime.Now:T}";

                            if (logger != null) logger.Log(capturedLevel, message);
                            else Debug.Log($"[{capturedLevel}] {message}");

                            return Task.CompletedTask;
                        });
            }

            return builder.Build();
        }

        private bool IsEnabled(LogLevel level)
        {
            LogConfig config = _services.TryGet<LogConfig>();
            return config == null || config.IsEnabled(level);
        }
    }
}
