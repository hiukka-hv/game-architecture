using System;

namespace UnityArchitect.Systems.Logging
{
    public interface ILogService
    {
        ILogService ForSource(
            string source);

        /// <summary>
        /// Returns whether messages at the specified level are currently enabled.
        /// Call this before constructing an expensive message.
        /// </summary>
        bool IsEnabled(
            LogLevel level);

        void Log(
            LogLevel level,
            string message);

        void Log(
            LogLevel level,
            string message,
            Exception exception);
    }
}
