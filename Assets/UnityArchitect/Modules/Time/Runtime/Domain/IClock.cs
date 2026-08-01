using System;

namespace UnityArchitect.Systems.Time
{
    public interface IClock
    {
        DateTimeOffset UtcNow { get; }

        long UnixTimeMilliseconds { get; }

        TimeSpan Elapsed { get; }
    }

    public interface IGameClock
    {
        float DeltaTime { get; }

        float UnscaledDeltaTime { get; }

        float FixedDeltaTime { get; }

        float TimeScale { get; }

        bool IsPaused { get; }

        event Action<float> TimeScaleChanged;

        void SetTimeScale(float value);

        void Pause();

        void Resume();
    }
}
