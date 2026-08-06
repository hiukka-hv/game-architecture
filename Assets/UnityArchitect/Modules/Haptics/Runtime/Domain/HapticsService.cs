using System;

namespace UnityArchitect.Systems.Haptics
{
    internal sealed class HapticsService : IHapticsService
    {
        private readonly IHapticsProvider _provider;
        private bool _enabled;

        public bool IsEnabled => _enabled;

        public HapticCapabilities Capabilities =>
            _provider.Capabilities;

        public HapticsService(
            IHapticsProvider provider,
            HapticsOptions options)
        {
            _provider = provider
                ?? throw new ArgumentNullException(nameof(provider));

            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            _enabled = options.EnabledByDefault;
        }

        public void SetEnabled(bool enabled)
        {
            _enabled = enabled;
        }

        public HapticPlayResult TryPlay(HapticPattern pattern)
        {
            ValidatePattern(pattern);

            if (!_enabled)
            {
                return HapticPlayResult.Disabled;
            }

            if (_provider.Capabilities == HapticCapabilities.None)
            {
                return HapticPlayResult.Unsupported;
            }

            return _provider.TryPlay(pattern);
        }

        private static void ValidatePattern(HapticPattern pattern)
        {
            switch (pattern)
            {
                case HapticPattern.Selection:
                case HapticPattern.Light:
                case HapticPattern.Medium:
                case HapticPattern.Heavy:
                case HapticPattern.Success:
                case HapticPattern.Warning:
                case HapticPattern.Error:
                    return;
                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(pattern),
                        pattern,
                        "Unsupported haptic pattern.");
            }
        }
    }
}
