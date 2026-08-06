namespace UnityArchitect.Systems.Haptics
{
    public interface IHapticsProvider
    {
        HapticCapabilities Capabilities { get; }

        HapticPlayResult TryPlay(HapticPattern pattern);
    }
}
