using System;
using UnityArchitect.Systems.Logging;
using UnityDebug = UnityEngine.Debug;

namespace UnityArchitect.Platforms.Unity.Logging
{
    internal sealed class UnityLogger : ILogger
    {
        public void Log(
            LogLevel level,
            string message)
        {
            Write(
                level,
                message);
        }

        public void Log(
            LogLevel level,
            string message,
            Exception exception)
        {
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