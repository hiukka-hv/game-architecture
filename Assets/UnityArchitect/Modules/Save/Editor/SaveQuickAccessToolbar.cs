#if UNITY_6000_3_OR_NEWER
using UnityEditor;
using UnityEditor.Toolbars;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Save.Editor
{
    internal static class SaveQuickAccessToolbar
    {
        private const string ElementId = "Unity Architect/Data";

        [MainToolbarElement(
            ElementId,
            defaultDockPosition = MainToolbarDockPosition.Left,
            defaultDockIndex = 21)]
        private static MainToolbarDropdown CreateControl()
        {
            return new MainToolbarDropdown(
                new MainToolbarContent(
                    "Data",
                    null,
                    "Inspect or clear local Editor data."),
                ShowMenu);
        }

        private static void ShowMenu(Rect rect)
        {
            var menu = new GenericMenu();
            SaveConfig config =
                SaveEditorDataUtility.FindDefaultConfig();
            bool editorBusy = SaveEditorDataUtility.IsEditorBusy();
            int saveCount = GetSaveCount(config);
            string directory = config == null ? null : config.ResolveDirectoryPath();
            if (config == null)
            {
                foreach (SaveConfig candidate in SaveEditorDataUtility.FindConfigs())
                {
                    SaveConfig selected = candidate;
                    menu.AddItem(new GUIContent("Choose Save Config/" + AssetDatabase.GetAssetPath(selected)),
                        false, () => SaveManagerWindow.Open(selected));
                }
            }

            menu.AddItem(
                new GUIContent("Open Save Manager"),
                false,
                () => SaveManagerWindow.Open(config));

            if (config == null)
            {
                menu.AddDisabledItem(
                    new GUIContent("Reveal Save Folder"));
            }
            else
            {
                menu.AddItem(
                    new GUIContent("Reveal Save Folder"),
                    false,
                    () => RunAction(
                        "Reveal Save Folder",
                        () => SaveEditorDataUtility.RevealSaveDirectory(
                            config)));
            }

            menu.AddSeparator(string.Empty);
            AddClearSavesItem(menu, config, directory, saveCount, editorBusy);
            AddClearPlayerPrefsItem(menu, editorBusy);
            AddClearAllItem(menu, config, directory, saveCount, editorBusy);
            menu.DropDown(rect);
        }

        private static void AddClearSavesItem(
            GenericMenu menu,
            SaveConfig config,
            string directory,
            int saveCount,
            bool editorBusy)
        {
            var label = new GUIContent(
                $"Clear Saves... ({saveCount})");
            if (config == null || saveCount == 0 || editorBusy)
            {
                menu.AddDisabledItem(label);
                return;
            }

            menu.AddItem(
                label,
                false,
                () => RunAction(
                    "Clear Local Saves",
                    () => ClearSavesWithConfirmation(
                        config, directory,
                        saveCount)));
        }

        private static void AddClearPlayerPrefsItem(
            GenericMenu menu,
            bool editorBusy)
        {
            var label = new GUIContent("Clear PlayerPrefs...");
            if (editorBusy)
            {
                menu.AddDisabledItem(label);
                return;
            }

            menu.AddItem(
                label,
                false,
                () => RunAction(
                    "Clear PlayerPrefs",
                    ClearPlayerPrefsWithConfirmation));
        }

        private static void AddClearAllItem(
            GenericMenu menu,
            SaveConfig config,
            string directory,
            int saveCount,
            bool editorBusy)
        {
            var label = new GUIContent("Clear All Local Data...");
            if (editorBusy || config == null)
            {
                menu.AddDisabledItem(label);
                return;
            }

            menu.AddItem(
                label,
                false,
                () => RunAction(
                    "Clear All Local Data",
                    () => ClearAllWithConfirmation(config, directory, saveCount)));
        }

        private static int GetSaveCount(SaveConfig config)
        {
            try
            {
                return SaveEditorDataUtility.FindSaveFiles(config).Length;
            }
            catch
            {
                return 0;
            }
        }

        private static void ClearSavesWithConfirmation(SaveConfig config, string directory, int saveCount)
        {
            SaveEditorDataUtility.ExecuteConfirmedDeletion(config, directory,
                () => EditorUtility.DisplayDialog("Clear Local Saves",
                    $"Delete {saveCount} Editor save file(s)?\nConfig: {config.name}\nDirectory: {directory}\n" +
                    "This cannot be undone.", "Clear Saves", "Cancel"),
                () => Debug.Log($"Cleared {SaveEditorDataUtility.DeleteSaveFiles(config)} Editor save file(s)."));
        }

        private static void ClearPlayerPrefsWithConfirmation()
        {
            SaveEditorDataUtility.ExecuteConfirmedDeletion(null, null,
                () => EditorUtility.DisplayDialog("Clear PlayerPrefs",
                    "Delete all PlayerPrefs for this Editor project? This cannot be undone.",
                    "Clear PlayerPrefs", "Cancel"),
                () =>
                {
                    PlayerPrefs.DeleteAll();
                    PlayerPrefs.Save();
                    Debug.Log("Cleared Editor PlayerPrefs.");
                });
        }

        private static void ClearAllWithConfirmation(SaveConfig config, string directory, int saveCount)
        {
            SaveEditorDataUtility.ExecuteConfirmedDeletion(config, directory,
                () => EditorUtility.DisplayDialog("Clear All Local Data",
                    $"Delete {saveCount} Editor save file(s) and all PlayerPrefs?\n" +
                    $"Config: {config.name}\nDirectory: {directory}\nThis cannot be undone.",
                    "Clear All", "Cancel"),
                () =>
                {
                    int deleted = SaveEditorDataUtility.DeleteSaveFiles(config);
                    PlayerPrefs.DeleteAll();
                    PlayerPrefs.Save();
                    Debug.Log($"Cleared {deleted} Editor save file(s) and all PlayerPrefs.");
                });
        }

        private static void RunAction(string title, System.Action action)
        {
            try
            {
                action();
            }
            catch (System.Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog(
                    title,
                    exception.Message,
                    "OK");
            }
        }
    }
}
#endif
