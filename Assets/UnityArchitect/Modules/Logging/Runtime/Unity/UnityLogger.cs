using System;
using UnityArchitect.Systems.Logging;
using UnityDebug = UnityEngine.Debug;

namespace UnityArchitect.Platforms.Unity.Logging
{
    internal sealed class UnityLogger : ILogger
    {
        private readonly LogConfig _config;

        public UnityLogger(
            LogConfig config = null)
        {
            _config = config;
        }

        public void Log(
            LogLevel level,
            string message)
        {
            if (!IsEnabled(level))
            {
                return;
            }

            Write(
                level,
                message);
        }

        public void Log(
            LogLevel level,
            string message,
            Exception exception)
        {
            if (!IsEnabled(level))
            {
                return;
            }

            if (exception == null)
            {
                Write(
                    level,
                    message);

                return;
            }

            string formattedMessage =
                FormatExceptionMessage(
                    message,
                    exception);

            Write(
                level,
                formattedMessage);
        }

        private bool IsEnabled(
            LogLevel level)
        {
            return _config == null ||
                   _config.IsEnabled(level);
        }

        private static void Write(
            LogLevel level,
            string message)
        {
            string normalizedMessage =
                message ?? string.Empty;

            switch (level)
            {
                case LogLevel.Trace:
                case LogLevel.Debug:
                case LogLevel.Information:
                    UnityDebug.Log(normalizedMessage);
                    break;

                case LogLevel.Warning:
                    UnityDebug.LogWarning(normalizedMessage);
                    break;

                case LogLevel.Error:
                case LogLevel.Critical:
                    UnityDebug.LogError(normalizedMessage);
                    break;

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(level),
                        level,
                        "Unsupported log level.");
            }
        }

        private static string FormatExceptionMessage(
            string message,
            Exception exception)
        {
            if (string.IsNullOrEmpty(message))
            {
                return exception.ToString();
            }

            return string.Concat(
                message,
                Environment.NewLine,
                exception);
        }
    }
}
