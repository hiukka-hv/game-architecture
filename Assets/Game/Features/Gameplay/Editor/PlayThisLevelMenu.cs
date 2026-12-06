using System.Linq;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Gameplay.Editor
{
    /// <summary>
    /// "Play This Level" on an Addressable level prefab: enters Play Mode through the Bootstrap scene with a level
    /// test override, so opening gameplay plays that prefab without saving progress. Restores the start scene and
    /// clears the override when Play Mode ends.
    /// </summary>
    [InitializeOnLoad]
    internal static class PlayThisLevelMenu
    {
        private const string MenuPath = "Assets/Play This Level";
        private const string PreviousStartScene = "Game.Gameplay.PlayThisLevel.PreviousStartScene";

        static PlayThisLevelMenu()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem(MenuPath, true)]
        private static bool CanPlay() => !EditorApplication.isPlayingOrWillChangePlaymode && Entry() != null;

        [MenuItem(MenuPath, false, 30)]
        private static void Play()
        {
            AddressableAssetEntry entry = Entry();
            string bootstrap = EditorBuildSettings.scenes.FirstOrDefault(scene => scene.enabled)?.path;
            if (entry == null || string.IsNullOrEmpty(bootstrap))
            {
                Debug.LogError("Play This Level needs an Addressable prefab and an enabled first scene in Build Settings.");
                return;
            }

            LevelTestOverride.Set(entry.address);
            SessionState.SetString(PreviousStartScene, AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(bootstrap);
            Debug.Log($"Playing level '{entry.address}' through {bootstrap}; open gameplay from the menu to play it.");
            EditorApplication.EnterPlaymode();
        }

        private static AddressableAssetEntry Entry()
        {
            if (!(Selection.activeObject is GameObject prefab) || !PrefabUtility.IsPartOfPrefabAsset(prefab))
            {
                return null;
            }

            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(prefab));
            return settings != null ? settings.FindAssetEntry(guid) : null;
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredEditMode || !LevelTestOverride.TryGet(out _))
            {
                return;
            }

            LevelTestOverride.Clear();
            string previous = SessionState.GetString(PreviousStartScene, string.Empty);
            EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(previous)
                ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(previous);
        }
    }
}
