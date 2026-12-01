using System;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityArchitect.Systems.Haptics;
using UnityArchitect.Systems.Threading;

[assembly: InternalsVisibleTo("UnityArchitect.Platforms.Unity.Haptics.Tests")]

namespace UnityArchitect.Platforms.Unity.Haptics
{
    internal sealed class UnityHapticsProvider : IHapticsProvider
    {
        private readonly IMainThreadDispatcher _mainThread;
        private readonly double _minimumIntervalSeconds;
        private readonly Func<double> _readTime;
        private readonly Action _vibrate;
        private double _nextAllowedTime;

        public HapticCapabilities Capabilities { get; }

        public UnityHapticsProvider(IMainThreadDispatcher mainThread, HapticsOptions options)
            : this(mainThread, options, SupportsVibration, ReadRealtime, Vibrate)
        {
        }

        internal UnityHapticsProvider(IMainThreadDispatcher mainThread, HapticsOptions options, Func<bool> supportsVibration, Func<double> readTime, Action vibrate)
        {
            _mainThread = mainThread ?? throw new ArgumentNullException(nameof(mainThread));
            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            if (supportsVibration == null)
            {
                throw new ArgumentNullException(nameof(supportsVibration));
            }

            _readTime = readTime ?? throw new ArgumentNullException(nameof(readTime));
            _vibrate = vibrate ?? throw new ArgumentNullException(nameof(vibrate));
            if (!_mainThread.IsMainThread)
            {
                throw new InvalidOperationException("Haptics provider initialization requires the Unity main thread.");
            }

            _minimumIntervalSeconds = options.MinimumIntervalSeconds;
            Capabilities = supportsVibration() ? HapticCapabilities.Basic : HapticCapabilities.None;
        }

        public HapticPlayResult TryPlay(HapticPattern pattern)
        {
            ValidatePattern(pattern);
            if (Capabilities == HapticCapabilities.None)
            {
                return HapticPlayResult.Unsupported;
            }

            if (!_mainThread.IsMainThread)
            {
                return HapticPlayResult.WrongThread;
            }

            double now = _readTime();
            if (now < _nextAllowedTime)
            {
                return HapticPlayResult.RateLimited;
            }

            try
            {
                _vibrate();
                _nextAllowedTime = now + _minimumIntervalSeconds;
                return HapticPlayResult.Played;
            }
            catch (Exception)
            {
                return HapticPlayResult.Failed;
            }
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
                    throw new ArgumentOutOfRangeException(nameof(pattern), pattern, "Unsupported haptic pattern.");
            }
        }

        private static bool SupportsVibration()
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            return SystemInfo.supportsVibration;
#else
            return false;
#endif
        }

        private static double ReadRealtime() => Time.realtimeSinceStartupAsDouble;

        private static void Vibrate()
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            Handheld.Vibrate();
#else
            throw new NotSupportedException("Vibration is not available on this platform.");
#endif
        }
    }
}
