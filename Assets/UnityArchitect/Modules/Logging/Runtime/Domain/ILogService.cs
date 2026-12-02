using System;

namespace UnityArchitect.Systems.Logging
{
    /// <summary>
    /// Writes leveled log messages, optionally scoped to a source name.
    /// </summary>
    public interface ILogService
    {
        /// <summary>
        /// Returns a logger whose output is tagged with the given source.
        /// </summary>
        ILogService ForSource(string source);

        /// <summary>
        /// Returns whether messages at the specified level are currently enabled.
        /// Call this before constructing an expensive message.
        /// </summary>
        bool IsEnabled(LogLevel level);

        /// <summary>
        /// Writes a message when the level is enabled; a null message is written as empty.
        /// </summary>
        void Log(LogLevel level, string message);

        /// <summary>
        /// Writes a message followed by the exception; a null exception is ignored.
        /// </summary>
        void Log(LogLevel level, string message, Exception exception);
    }
}
