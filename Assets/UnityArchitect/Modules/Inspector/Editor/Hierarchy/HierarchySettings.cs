using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Inspector.Editor
{
    /// <summary>Per-machine switches of the Hierarchy decoration, edited under Preferences.</summary>
    internal static class HierarchySettings
    {
        private const string Prefix = "UnityArchitect.Hierarchy.";

        public static bool Enabled { get => Read("Enabled"); set => Write("Enabled", value); }
        public static bool Headers { get => Read("Headers"); set => Write("Headers", value); }
        public static bool ComponentIcons { get => Read("ComponentIcons"); set => Write("ComponentIcons", value); }
        public static bool ActiveToggle { get => Read("ActiveToggle"); set => Write("ActiveToggle", value); }
        public static bool MissingScripts { get => Read("MissingScripts"); set => Write("MissingScripts", value); }
        public static bool ArchitectureMarkers { get => Read("ArchitectureMarkers"); set => Write("ArchitectureMarkers", value); }

        [SettingsProvider]
        private static SettingsProvider CreateProvider()
        {
            return new SettingsProvider("Preferences/Unity Architect/Hierarchy", SettingsScope.User)
            {
                guiHandler = _ => Draw(),
                keywords = new[] { "hierarchy", "header", "icons", "missing script" }
            };
        }

        private static void Draw()
        {
            EditorGUI.BeginChangeCheck();
            Enabled = EditorGUILayout.ToggleLeft("Decorate the Hierarchy window", Enabled);
            using (new EditorGUI.DisabledScope(!Enabled))
            using (new EditorGUI.IndentLevelScope())
            {
                Headers = EditorGUILayout.ToggleLeft("Header bands for objects named \"--- Name ---\"", Headers);
                ComponentIcons = EditorGUILayout.ToggleLeft("Component icons", ComponentIcons);
                ActiveToggle = EditorGUILayout.ToggleLeft("Active toggle", ActiveToggle);
                MissingScripts = EditorGUILayout.ToggleLeft("Missing script warning", MissingScripts);
                ArchitectureMarkers = EditorGUILayout.ToggleLeft("Marker on architecture objects", ArchitectureMarkers);
            }

            if (EditorGUI.EndChangeCheck())
            {
                EditorApplication.RepaintHierarchyWindow();
            }
        }

        private static bool Read(string key)
        {
            return EditorPrefs.GetBool(Prefix + key, true);
        }

        private static void Write(string key, bool value)
        {
            EditorPrefs.SetBool(Prefix + key, value);
        }
    }
}
