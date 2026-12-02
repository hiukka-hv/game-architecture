using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Save;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Platforms.Unity.Save.Editor
{
    public sealed partial class SaveManagerWindow : EditorWindow
    {
        [Serializable]
        private sealed class SaveEnvelopeProbe
        {
            public int FormatVersion = 0;
            public int SchemaVersion = 0;
            public string Payload = string.Empty;
            public string PayloadChecksum = string.Empty;
        }

        private sealed class SaveFileEntry
        {
            public string Key;
            public string Path;
            public long Size;
            public DateTime ModifiedUtc;
            public bool IsValid;
            public string Format;
            public string Schema;
            public string Preview;
            public string Error;
            public string Integrity;
            public GUIContent PrimaryContent;
            public GUIContent SecondaryContent;
            public GUIContent BadgeContent;
            public string SizeText;
            public string ModifiedText;

            public void RefreshDisplay()
            {
                SizeText = FormatBytes(Size);
                ModifiedText = ModifiedUtc.ToString("O");
                PrimaryContent = new GUIContent(Key, Path);
                SecondaryContent = new GUIContent(
                    $"{Format} · {SizeText}",
                    $"{Format} · {Integrity}");
                BadgeContent = new GUIContent(IsValid ? string.Empty : "Error", Error);
            }
        }
    }
}
