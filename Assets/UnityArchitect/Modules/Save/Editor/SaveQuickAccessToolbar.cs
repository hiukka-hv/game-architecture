using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Save.Editor
{
    internal static class SaveQuickAccessToolbar
    {
        [MenuItem("Data/Open Save Folder", false, 0)]
        private static void OpenFolder() => WithConfig("Open Save Folder",
            config => SaveEditorDataUtility.RevealSaveDirectory(config));

        [MenuItem("Data/Open Save Manager", false, 1)]
        private static void OpenManager() => SaveManagerWindow.Open();

        [MenuItem("Data/Clear Save Files...", false, 100)]
        private static void ClearFiles() => WithConfig("Clear Save Files",
            config => ClearSavesWithConfirmation(config, config.ResolveDirectoryPath(), GetSaveCount(config)));

        [MenuItem("Data/Clear PlayerPrefs...", false, 101)]
        private static void ClearPrefs() => RunAction("Clear PlayerPrefs", ClearPlayerPrefsWithConfirmation);

        [MenuItem("Data/Clear All Local Data...", false, 102)]
        private static void ClearAll() => WithConfig("Clear All Local Data",
            config => ClearAllWithConfirmation(config, config.ResolveDirectoryPath(), GetSaveCount(config)));

        [MenuItem("Data/Clear Save Files...", true)]
        [MenuItem("Data/Clear PlayerPrefs...", true)]
        [MenuItem("Data/Clear All Local Data...", true)]
        private static bool CanClear() => !SaveEditorDataUtility.IsEditorBusy();

        private static void WithConfig(string title, System.Action<SaveConfig> action)
        {
            RunAction(title, () =>
            {
                SaveConfig config = SaveEditorDataUtility.FindDefaultConfig();
                if (config == null)
                {
                    EditorUtility.DisplayDialog(title,
                        "Select a Save Config in Save Manager. The Data menu uses that selection.", "OK");
                    SaveManagerWindow.Open();
                    return;
                }

                action(config);
            });
        }

        private static int GetSaveCount(SaveConfig config)
        {
            return SaveEditorDataUtility.FindSaveFiles(config).Length;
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
