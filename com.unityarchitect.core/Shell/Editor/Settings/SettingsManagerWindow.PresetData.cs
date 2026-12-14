using System;
using Game.Settings;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Platforms.Unity.Quality;
using UnityArchitect.Platforms.Unity.Save.Editor;

namespace Game.Editor
{
    public sealed partial class SettingsManagerWindow
    {
        [Serializable]
        private sealed class SettingsPreset
        {
            public int FormatVersion;
            public GameSettingsData Settings;
        }
    }
}
