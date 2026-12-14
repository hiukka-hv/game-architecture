namespace UnityArchitect.Systems.Haptics
{
    /// <summary>Plays semantic haptic patterns with enable and rate limiting.</summary>
    public interface IHapticsService
    {
        bool IsEnabled { get; }

        HapticCapabilities Capabilities { get; }

        void SetEnabled(bool enabled);

        HapticPlayResult TryPlay(HapticPattern pattern);
    }
}
