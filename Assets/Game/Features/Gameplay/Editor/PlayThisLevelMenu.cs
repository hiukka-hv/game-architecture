using System;
using System.Linq;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Gameplay.Editor
{
    /// <summary>
    /// "Play This Level" on an Addressable level prefab: enters Play Mode through the Bootstrap scene with a level
    /// test override, waits for startup and opens gameplay, which plays that prefab without saving progress.
    /// Restores the start scene and clears the override when Play Mode ends. Editor main thread only.
    /// </summary>
    [InitializeOnLoad]
    internal static class PlayThisLevelMenu
    {
        private const string MenuPath = "Assets/Play This Level";
        private const string PreviousStartScene = "Game.Gameplay.PlayThisLevel.PreviousStartScene";
        private const float StartupTimeoutSeconds = 60f;

        static PlayThisLevelMenu()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem(MenuPath, true)]
        private static bool CanPlay() => !EditorApplication.isPlayingOrWillChangePlaymode && Entry() != null;

        [MenuItem(MenuPath, false, 30)]
        private static void PlaySelected() => Play(Entry()?.address);

        /// <summary>Enters Play Mode and opens gameplay on the level at this Addressables address.</summary>
        internal static void Play(string address)
        {
            string bootstrap = EditorBuildSettings.scenes.FirstOrDefault(scene => scene.enabled)?.path;
            if (string.IsNullOrEmpty(address) || string.IsNullOrEmpty(bootstrap) ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("Play This Level needs an Addressable level, an enabled first scene in Build Settings " +
                    "and Edit Mode.");
                return;
            }

            LevelTestOverride.Set(address);
            SessionState.SetString(PreviousStartScene, AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(bootstrap);
            Debug.Log($"Playing level '{address}' through {bootstrap}.");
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
            if (!LevelTestOverride.TryGet(out _))
            {
                return;
            }

            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                _ = OpenGameplayAsync();
                return;
            }

            if (change != PlayModeStateChange.EnteredEditMode)
            {
                return;
            }

            LevelTestOverride.Clear();
            string previous = SessionState.GetString(PreviousStartScene, string.Empty);
            EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(previous)
                ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(previous);
        }

        // Waits for the app to finish startup, then navigates from the initial route into gameplay.
        private static async Task OpenGameplayAsync()
        {
            try
            {
                float deadline = Time.realtimeSinceStartup + StartupTimeoutSeconds;
                UnityApplicationBootstrap bootstrap = null;
                while (bootstrap == null && Application.isPlaying && Time.realtimeSinceStartup < deadline)
                {
                    bootstrap = UnityEngine.Object.FindAnyObjectByType<UnityApplicationBootstrap>();
                    await UniTask.Yield();
                }

                if (bootstrap == null)
                {
                    throw new InvalidOperationException("No application bootstrap was found after entering Play Mode.");
                }

                await bootstrap.WaitForStartupAsync();
                IServiceProvider services = bootstrap.Application.Services;
                ApplicationRoute route = services.GetRequiredService<GameplayConfig>().Route;
                await services.GetRequiredService<IApplicationRouteNavigator>().NavigateAsync(route);
            }
            catch (Exception exception) when (Application.isPlaying)
            {
                Debug.LogException(new InvalidOperationException("Play This Level could not open gameplay.", exception));
            }
        }
    }
}
