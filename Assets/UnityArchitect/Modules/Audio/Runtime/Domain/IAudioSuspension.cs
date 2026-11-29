using System;

namespace UnityArchitect.Systems.Audio
{
    /// <summary>Silences all game audio while any suspension handle is held.</summary>
    /// <remarks>
    /// Use for interruptions that own the screen and their own sound, such as a
    /// full-screen advertisement. Handles are counted: audio resumes when the
    /// last one is disposed. Volume and mute settings are not changed.
    /// </remarks>
    public interface IAudioSuspension
    {
        bool IsSuspended { get; }

        IDisposable AcquireSuspension();
    }
}
