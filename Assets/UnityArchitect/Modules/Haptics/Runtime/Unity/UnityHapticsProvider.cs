using System;
using UnityEngine;
using UnityArchitect.Systems.Haptics;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Haptics
{
    internal sealed class UnityHapticsProvider : IHapticsProvider
    {
        private readonly IMainThreadDispatcher _mainThread;
        private readonly double _minimumIntervalSeconds;
        private double _nextAllowedTime;

        public HapticCapabilities Capabilities
        {
            get
            {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
                return HapticCapabilities.Basic;
#else
                return HapticCapabilities.None;
#endif
            }
        }

        public UnityHapticsProvider(
            IMainThreadDispatcher mainThread,
            HapticsOptions options)
        {
            _mainThread = mainThread
                ?? throw new ArgumentNullException(nameof(mainThread));

            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            _minimumIntervalSeconds = options.MinimumIntervalSeconds;
        }

        public HapticPlayResult TryPlay(HapticPattern pattern)
        {
            if (Capabilities == HapticCapabilities.None)
            {
                return HapticPlayResult.Unsupported;
            }

            if (!_mainThread.IsMainThread)
            {
                return HapticPlayResult.WrongThread;
            }

            double now = Time.realtimeSinceStartupAsDouble;
            if (now < _nextAllowedTime)
            {
                return HapticPlayResult.RateLimited;
            }

#if UNITY_ANDROID || UNITY_IOS
            // Handheld exists only for mobile build targets; other players report Unsupported above.
            try
            {
                Handheld.Vibrate();
                _nextAllowedTime = now + _minimumIntervalSeconds;
                return HapticPlayResult.Played;
            }
            catch
            {
                return HapticPlayResult.Failed;
            }
#else
            return HapticPlayResult.Unsupported;
#endif
        }
    }
}
