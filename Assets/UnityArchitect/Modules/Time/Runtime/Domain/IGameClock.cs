using System;

namespace UnityArchitect.Systems.Time
{
    /// <summary>
    /// Provides Unity game-time values. Mutating operations must run on the
    /// Unity main thread.
    /// </summary>
    public interface IGameClock
    {
        float DeltaTime { get; }

        float UnscaledDeltaTime { get; }

        float FixedDeltaTime { get; }

        float TimeScale { get; }

        /// <summary>
        /// Gets the positive time scale that will be active after every owned
        /// pause has been released.
        /// </summary>
        float DesiredTimeScale { get; }

        bool IsPaused { get; }

        event Action<float> TimeScaleChanged;

        /// <summary>
        /// Sets the positive time scale used now or after active pauses end.
        /// </summary>
        void SetTimeScale(float value);

        /// <summary>
        /// Acquires one pause owner. Game time resumes only after every active
        /// handle has been disposed.
        /// </summary>
        IGamePauseHandle AcquirePause();
    }
}
