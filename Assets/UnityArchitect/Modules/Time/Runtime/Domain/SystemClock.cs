using System;
using System.Diagnostics;

namespace UnityArchitect.Systems.Time
{
    internal sealed class SystemClock : IClock
    {
        private readonly long _startedAt = Stopwatch.GetTimestamp();

        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;

        public long UnixTimeMilliseconds =>
            DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        public TimeSpan Elapsed
        {
            get
            {
                long ticks = Stopwatch.GetTimestamp() - _startedAt;
                double seconds = ticks / (double)Stopwatch.Frequency;
                return TimeSpan.FromSeconds(seconds);
            }
        }
    }
}
