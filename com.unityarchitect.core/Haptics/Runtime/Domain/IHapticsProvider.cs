namespace UnityArchitect.Systems.Haptics
{
    /// <summary>Platform provider that produces the haptic feedback.</summary>
    public interface IHapticsProvider
    {
        HapticCapabilities Capabilities { get; }

        HapticPlayResult TryPlay(HapticPattern pattern);
    }
}
