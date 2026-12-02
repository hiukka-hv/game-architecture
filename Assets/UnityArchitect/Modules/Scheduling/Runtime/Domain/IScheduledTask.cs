using System;

namespace UnityArchitect.Systems.Scheduling
{
    /// <summary>
    /// Owns one scheduled callback. Dispose it to cancel pending work.
    /// Cancellation does not interrupt a callback that has already started.
    /// </summary>
    public interface IScheduledTask : IDisposable
    {
        bool IsActive { get; }
    }
}
