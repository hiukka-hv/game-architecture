using System;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityArchitect.Systems.Haptics;
using UnityArchitect.Systems.Threading;

[assembly: InternalsVisibleTo("UnityArchitect.Platforms.Unity.Haptics.Tests")]

namespace UnityArchitect.Platforms.Unity.Haptics
{
    /// <summary>
    /// Plays each pattern on the device as its own feedback (see <see cref="NativeHaptics"/>), at most once per
    /// minimum interval. Capability is probed once at construction; plays only on the main thread.
    /// </summary>
    internal sealed class UnityHapticsProvider : IHapticsProvider
    {
        private readonly IMainThreadDispatcher _mainThread;
        private readonly double _minimumIntervalSeconds;
        private readonly Func<double> _readTime;
        private readonly Action<HapticPattern> _vibrate;
        private double _nextAllowedTime;

        public HapticCapabilities Capabilities { get; }

        public UnityHapticsProvider(IMainThreadDispatcher mainThread, HapticsOptions options, HapticPulse[] pulses)
            : this(mainThread, options, SupportsVibration, ReadRealtime, VibrateWith(pulses))
        {
        }

        internal UnityHapticsProvider(
            IMainThreadDispatcher mainThread,
            HapticsOptions options,
            Func<bool> supportsVibration,
            Func<double> readTime,
            Action<HapticPattern> vibrate)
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
            Capabilities = supportsVibration()
                ? HapticCapabilities.Basic | HapticCapabilities.SemanticPatterns
                : HapticCapabilities.None;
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
                _vibrate(pattern);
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
            if (!Enum.IsDefined(typeof(HapticPattern), pattern))
            {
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

        private static Action<HapticPattern> VibrateWith(HapticPulse[] pulses)
        {
            if (pulses == null)
            {
                throw new ArgumentNullException(nameof(pulses));
            }

            if (pulses.Length != Enum.GetValues(typeof(HapticPattern)).Length)
            {
                throw new ArgumentException("One pulse is needed for every haptic pattern.", nameof(pulses));
            }

            return pattern => NativeHaptics.Play(pattern, pulses[(int)pattern]);
        }
    }
}
