using System;

namespace UnityArchitect.Systems.Logging
{
    public static class LoggerExtensions
    {
        public static void LogTrace(
            this ILogger logger,
            string message)
        {
            EnsureLogger(logger);

            logger.Log(
                LogLevel.Trace,
                message);
        }

        public static void LogDebug(
            this ILogger logger,
            string message)
        {
            EnsureLogger(logger);

            logger.Log(
                LogLevel.Debug,
                message);
        }

        public static void LogInformation(
            this ILogger logger,
            string message)
        {
            EnsureLogger(logger);

            logger.Log(
                LogLevel.Information,
                message);
        }

        public static void LogWarning(
            this ILogger logger,
            string message)
        {
            EnsureLogger(logger);

            logger.Log(
                LogLevel.Warning,
                message);
        }

        public static void LogError(
            this ILogger logger,
            string message)
        {
            EnsureLogger(logger);

            logger.Log(
                LogLevel.Error,
                message);
        }

        public static void LogError(
            this ILogger logger,
            string message,
            Exception exception)
        {
            EnsureLogger(logger);

            logger.Log(
                LogLevel.Error,
                message,
                exception);
        }

        public static void LogCritical(
            this ILogger logger,
            string message)
        {
            EnsureLogger(logger);

            logger.Log(
                LogLevel.Critical,
                message);
        }

        public static void LogCritical(
            this ILogger logger,
            string message,
            Exception exception)
        {
            EnsureLogger(logger);

            logger.Log(
                LogLevel.Critical,
                message,
                exception);
        }

        private static void EnsureLogger(
            ILogger logger)
        {
            if (logger == null)
            {
                throw new ArgumentNullException(nameof(logger));
            }
        }
    }
}