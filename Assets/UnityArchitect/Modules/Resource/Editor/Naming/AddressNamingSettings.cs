using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Resource.Editor
{
    /// <summary>
    /// Project-wide switch for file-name Addressable addresses, stored in ProjectSettings so it is shared through
    /// version control. Editor main thread only.
    /// </summary>
    [FilePath("ProjectSettings/UnityArchitectAddressNaming.asset", FilePathAttribute.Location.ProjectFolder)]
    public sealed class AddressNamingSettings : ScriptableSingleton<AddressNamingSettings>
    {
        public const string DefaultManualLabel = "manual-address";

        [SerializeField]
        [Tooltip("Give every Addressable asset under Assets the address of its file name, kept up to date on " +
            "rename, move and when an asset becomes Addressable.")]
        private bool enabled = true;

        [SerializeField]
        [Tooltip("Assets (or Addressable folders) with this label keep the address set by hand.")]
        private string manualLabel = DefaultManualLabel;

        public bool Enabled => enabled;
        public string ManualLabel => string.IsNullOrWhiteSpace(manualLabel) ? DefaultManualLabel : manualLabel.Trim();

        internal void Save() => Save(true);
    }

    /// <summary>Shows <see cref="AddressNamingSettings"/> under Project Settings.</summary>
    internal static class AddressNamingSettingsProvider
    {
        [SettingsProvider]
        public static SettingsProvider Create()
        {
            return new SettingsProvider("Project/Unity Architect/Address Naming", SettingsScope.Project)
            {
                guiHandler = _ =>
                {
                    AddressNamingSettings settings = AddressNamingSettings.instance;
                    settings.hideFlags &= ~HideFlags.NotEditable;
                    var serialized = new SerializedObject(settings);
                    EditorGUI.BeginChangeCheck();
                    EditorGUILayout.PropertyField(serialized.FindProperty("enabled"));
                    EditorGUILayout.PropertyField(serialized.FindProperty("manualLabel"));
                    if (EditorGUI.EndChangeCheck())
                    {
                        serialized.ApplyModifiedPropertiesWithoutUndo();
                        settings.Save();
                    }

                    EditorGUILayout.HelpBox("Groups stay as you arrange them: mark a folder Addressable in a group " +
                        "and every asset saved in it joins that group under its file name.", MessageType.Info);
                    if (GUILayout.Button("Preview / Apply File-Name Addresses..."))
                    {
                        AddressNamingMigration.Run();
                    }
                },
                keywords = new[] { "Addressables", "address", "naming" },
            };
        }
    }
}
