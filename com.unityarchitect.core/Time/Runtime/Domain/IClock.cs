using System;

namespace UnityArchitect.Systems.Time
{
    /// <summary>
    /// Provides wall-clock and process-relative monotonic time.
    /// </summary>
    public interface IClock
    {
        /// <summary>
        /// Gets UTC wall-clock time. Device clock corrections can move it.
        /// </summary>
        DateTimeOffset UtcNow { get; }

        /// <summary>
        /// Gets <see cref="UtcNow"/> as Unix epoch milliseconds.
        /// </summary>
        long UnixTimeMilliseconds { get; }

        /// <summary>
        /// Gets monotonic elapsed time since this clock was created.
        /// </summary>
        TimeSpan Elapsed { get; }
    }
}
