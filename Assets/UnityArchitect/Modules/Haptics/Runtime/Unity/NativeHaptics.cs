using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityArchitect.Systems.Haptics;

namespace UnityArchitect.Platforms.Unity.Haptics
{
    /// <summary>
    /// Device calls for one pattern. Android plays the pattern's pulse through the system Vibrator (a one-shot
    /// with amplitude from Android 8, a plain timed vibration before); iOS plays the pattern's system feedback
    /// (selection, impact or notification). Main thread only; the Android handles are created on first use and
    /// kept for the process.
    /// </summary>
    internal static class NativeHaptics
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        private const int OneShotSdk = 26;
        private static AndroidJavaObject _vibrator;
        private static AndroidJavaClass _effects;
        private static int _sdk;
        private static bool _resolved;

        public static void Play(HapticPattern pattern, HapticPulse pulse)
        {
            Resolve();
            if (_vibrator == null)
            {
                // No system Vibrator handle: Unity's plain vibration (this call also keeps the VIBRATE permission).
                Handheld.Vibrate();
                return;
            }

            long duration = pulse.DurationMs;
            if (_sdk < OneShotSdk)
            {
                _vibrator.Call("vibrate", duration);
                return;
            }

            using (AndroidJavaObject effect = _effects.CallStatic<AndroidJavaObject>("createOneShot", duration,
                       pulse.Amplitude))
            {
                _vibrator.Call("vibrate", effect);
            }
        }

        private static void Resolve()
        {
            if (_resolved)
            {
                return;
            }

            _resolved = true;
            using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
            {
                _sdk = version.GetStatic<int>("SDK_INT");
            }

            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                _vibrator = activity?.Call<AndroidJavaObject>("getSystemService", "vibrator");
            }

            if (_vibrator != null && _sdk >= OneShotSdk)
            {
                _effects = new AndroidJavaClass("android.os.VibrationEffect");
            }
        }
#elif UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void UnityArchitectHapticsPlay(int pattern);

        public static void Play(HapticPattern pattern, HapticPulse pulse) => UnityArchitectHapticsPlay((int)pattern);
#else
        public static void Play(HapticPattern pattern, HapticPulse pulse) =>
            throw new NotSupportedException("Vibration is not available on this platform.");
#endif
    }
}
