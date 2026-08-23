using System;

namespace UnityArchitect.Systems.Logging
{
    public static class LogServiceExtensions
    {
        public static ILogService For<TSource>(
            this ILogService logging)
        {
            EnsureService(logging);
            return logging.ForSource(typeof(TSource).Name);
        }

        public static void Trace(
            this ILogService logging,
            string message)
        {
            Write(logging, LogLevel.Trace, message);
        }

        public static void Debug(
            this ILogService logging,
            string message)
        {
            Write(logging, LogLevel.Debug, message);
        }

        public static void Information(
            this ILogService logging,
            string message)
        {
            Write(logging, LogLevel.Information, message);
        }

        public static void Warning(
            this ILogService logging,
            string message)
        {
            Write(logging, LogLevel.Warning, message);
        }

        public static void Warning(
            this ILogService logging,
            string message,
            Exception exception)
        {
            Write(logging, LogLevel.Warning, message, exception);
        }

        public static void Error(
            this ILogService logging,
            string message)
        {
            Write(logging, LogLevel.Error, message);
        }

        public static void Error(
            this ILogService logging,
            string message,
            Exception exception)
        {
            Write(logging, LogLevel.Error, message, exception);
        }

        public static void Critical(
            this ILogService logging,
            string message)
        {
            Write(logging, LogLevel.Critical, message);
        }

        public static void Critical(
            this ILogService logging,
            string message,
            Exception exception)
        {
            Write(logging, LogLevel.Critical, message, exception);
        }

        private static void Write(
            ILogService logging,
            LogLevel level,
            string message)
        {
            EnsureService(logging);
            logging.Log(level, message);
        }

        private static void Write(
            ILogService logging,
            LogLevel level,
            string message,
            Exception exception)
        {
            EnsureService(logging);
            logging.Log(level, message, exception);
        }

        private static void EnsureService(
            ILogService logging)
        {
            if (logging == null)
            {
                throw new ArgumentNullException(nameof(logging));
            }
        }
    }
}
