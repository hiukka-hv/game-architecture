using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Diagnostics
{
    /// <summary>What a tester can hide: the debug overlays drawn over the game, and the game's own UI.</summary>
    public enum DebugOverlay
    {
        /// <summary>The floating debug shortcut buttons, such as level Back and Next.</summary>
        Shortcuts,

        /// <summary>The FPS launcher that opens the Diagnostics panel.</summary>
        Fps,

        /// <summary>Log messages shown as toasts on screen.</summary>
        Logs,

        /// <summary>The gameplay UI the game chooses to hide for clean videos and screenshots.</summary>
        GameUi
    }

    /// <summary>
    /// Which debug overlays show. One instance per application, made by the composition root before the installers
    /// run; the overlays read it and follow <see cref="Changed"/>. Choices are kept in PlayerPrefs, so a hidden
    /// overlay stays hidden across launches (for videos and screenshots). Every overlay shows by default,
    /// and <see cref="DebugOverlay.GameUi"/> always shows in a build without debug. Main thread only, except
    /// <see cref="IsShown"/>, which any thread may read.
    /// </summary>
    public sealed class DebugOverlaySettings
    {
        internal const string KeyPrefix = "unityarchitect.debug.overlay.";

        private readonly bool[] _shown;

        /// <param name="isDebugEnabled">False for a player's build, where a choice left by a test build must not hide
        /// the game's UI: nothing there could bring it back.</param>
        public DebugOverlaySettings(bool isDebugEnabled = true)
        {
            Array overlays = Enum.GetValues(typeof(DebugOverlay));
            _shown = new bool[overlays.Length];
            foreach (DebugOverlay overlay in overlays)
            {
                _shown[(int)overlay] = PlayerPrefs.GetInt(KeyOf(overlay), 1) != 0
                    || (overlay == DebugOverlay.GameUi && !isDebugEnabled);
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
