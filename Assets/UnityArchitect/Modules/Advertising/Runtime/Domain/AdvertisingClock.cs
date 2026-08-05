using System.Diagnostics;

namespace UnityArchitect.Systems.Advertising
{
    internal interface IAdvertisingClock
    {
        double ElapsedSeconds { get; }
    }

    internal sealed class SystemAdvertisingClock : IAdvertisingClock
    {
        private readonly Stopwatch _stopwatch = Stopwatch.StartNew();

        public double ElapsedSeconds => _stopwatch.Elapsed.TotalSeconds;
    }
}
