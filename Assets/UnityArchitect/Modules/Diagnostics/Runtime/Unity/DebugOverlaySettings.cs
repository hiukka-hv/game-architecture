using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Diagnostics
{
    /// <summary>The debug overlays drawn over the game that a tester can hide.</summary>
    public enum DebugOverlay
    {
        /// <summary>The floating debug shortcut buttons, such as level Back and Next.</summary>
        Shortcuts,

        /// <summary>The FPS launcher that opens the Diagnostics panel.</summary>
        Fps,

        /// <summary>Log messages shown as toasts on screen.</summary>
        Logs
    }

    /// <summary>
    /// Which debug overlays show. One instance per application, made by the composition root before the installers
    /// run; the overlays read it and follow <see cref="Changed"/>. Choices are kept in PlayerPrefs, so a hidden
    /// overlay stays hidden across launches (for videos and screenshots). Every overlay shows by default.
    /// Main thread only, except <see cref="IsShown"/>, which any thread may read.
    /// </summary>
    public sealed class DebugOverlaySettings
    {
        internal const string KeyPrefix = "unityarchitect.debug.overlay.";

        private readonly bool[] _shown;

        public DebugOverlaySettings()
        {
            Array overlays = Enum.GetValues(typeof(DebugOverlay));
            _shown = new bool[overlays.Length];
            foreach (DebugOverlay overlay in overlays)
            {
                _shown[(int)overlay] = PlayerPrefs.GetInt(KeyOf(overlay), 1) != 0;
            }
        }

        /// <summary>Raised on the main thread after an overlay was shown or hidden.</summary>
        public event Action<DebugOverlay> Changed;

        public bool IsShown(DebugOverlay overlay) => _shown[(int)overlay];

        public void SetShown(DebugOverlay overlay, bool shown)
        {
            if (_shown[(int)overlay] == shown)
            {
                return;
            }

            _shown[(int)overlay] = shown;
            PlayerPrefs.SetInt(KeyOf(overlay), shown ? 1 : 0);
            PlayerPrefs.Save();
            Changed?.Invoke(overlay);
        }

        internal static string KeyOf(DebugOverlay overlay) => KeyPrefix + overlay.ToString().ToLowerInvariant();
    }
}
