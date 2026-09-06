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
            AddClearSavesItem(menu, config, saveCount, editorBusy);
            AddClearPlayerPrefsItem(menu, editorBusy);
            AddClearAllItem(menu, config, saveCount, editorBusy);
            menu.DropDown(rect);
        }

        private static void AddClearSavesItem(
            GenericMenu menu,
            SaveConfig config,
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
                        config,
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
            int saveCount,
            bool editorBusy)
        {
            var label = new GUIContent("Clear All Local Data...");
            if (editorBusy)
            {
                menu.AddDisabledItem(label);
                return;
            }

            menu.AddItem(
                label,
                false,
                () => RunAction(
                    "Clear All Local Data",
                    () => ClearAllWithConfirmation(config, saveCount)));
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

        private static void ClearSavesWithConfirmation(
            SaveConfig config,
            int saveCount)
        {
            if (!EditorUtility.DisplayDialog(
                    "Clear Local Saves",
                    $"Delete {saveCount} Editor save file(s)? " +
                    "This cannot be undone.",
                    "Clear Saves",
                    "Cancel"))
            {
                return;
            }

            int deleted = SaveEditorDataUtility.DeleteSaveFiles(config);
            Debug.Log($"Cleared {deleted} Editor save file(s).");
        }

        private static void ClearPlayerPrefsWithConfirmation()
        {
            if (!EditorUtility.DisplayDialog(
                    "Clear PlayerPrefs",
                    "Delete all PlayerPrefs for this Editor project? " +
                    "This cannot be undone.",
                    "Clear PlayerPrefs",
                    "Cancel"))
            {
                return;
            }

            PlayerPrefs.DeleteAll();
            PlayerPrefs.Save();
            Debug.Log("Cleared Editor PlayerPrefs.");
        }

        private static void ClearAllWithConfirmation(
            SaveConfig config,
            int saveCount)
        {
            if (!EditorUtility.DisplayDialog(
                    "Clear All Local Data",
                    $"Delete {saveCount} Editor save file(s) and all " +
                    "PlayerPrefs? This cannot be undone.",
                    "Clear All",
                    "Cancel"))
            {
                return;
            }

            int deleted = config == null
                ? 0
                : SaveEditorDataUtility.DeleteSaveFiles(config);
            PlayerPrefs.DeleteAll();
            PlayerPrefs.Save();
            Debug.Log(
                $"Cleared {deleted} Editor save file(s) and all " +
                "PlayerPrefs.");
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
