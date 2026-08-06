namespace UnityArchitect.Systems.Haptics
{
    public interface IHapticsService
    {
        bool IsEnabled { get; }

        HapticCapabilities Capabilities { get; }

        void SetEnabled(bool enabled);

        HapticPlayResult TryPlay(HapticPattern pattern);
    }
}
