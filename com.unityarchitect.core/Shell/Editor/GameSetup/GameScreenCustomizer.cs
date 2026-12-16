using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Game.Bootstrap;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Editor
{
    /// <summary>
    /// Gives the game its own version of a screen a package scene mounts: for a config with a
    /// <see cref="ScreenPrefabAttribute"/> field, the game gets a copy of the config (unless it already has one of
    /// that type), a prefab variant of the screen in its own folder, and the config listed in its feature set. The
    /// variant follows later changes to the package's prefab; the game changes it freely. Editor only.
    /// </summary>
    internal static class GameScreenCustomizer
    {
        private const string MenuPath = "Assets/Unity Architect/Customize Screen For Game";
        private static readonly string[] Scenes = { "Bootstrap", "Splash", "Persistent", "Loading", "Menu", "Gameplay" };

        [MenuItem(MenuPath, true)]
        private static bool CanCustomize() => Selection.activeObject is ScriptableObject config && PrefabField(config) != null;

        [MenuItem(MenuPath)]
        private static void CustomizeSelection()
        {
            string gameFolder = TemplateExampleCopy.FindGameFolder();
            if (gameFolder == null)
            {
                EditorUtility.DisplayDialog("Customize Screen For Game",
                    "No game feature set under Assets/Game/<Game>/Resources/GameFeatures. Run Game Setup first.", "OK");
                return;
            }

            try
            {
                string variant = Customize((ScriptableObject)Selection.activeObject, gameFolder);
                Debug.Log($"The game shows {variant}. Change it freely; it follows the package's prefab.",
                    AssetDatabase.LoadMainAssetAtPath(variant));
            }
            catch (InvalidOperationException exception)
            {
                EditorUtility.DisplayDialog("Customize Screen For Game", exception.Message, "OK");
            }
        }

        /// <summary>Makes the game's config and variant for <paramref name="source"/>; returns the variant's path.</summary>
        internal static string Customize(ScriptableObject source, string gameFolder)
        {
            FieldInfo field = PrefabField(source) ??
                throw new InvalidOperationException($"{source.name} names no screen prefab.");
            string game = Path.GetFileName(gameFolder);
            GameFeatureSet featureSet = GameSetupWiring.FindGameFeatureSet(game) ??
                throw new InvalidOperationException($"{game} has no Game feature set.");
            ScriptableObject config = GameConfigOf(featureSet, source.GetType()) ?? CopyConfig(source, gameFolder, game);
            var prefab = field.GetValue(config) as GameObject ?? field.GetValue(source) as GameObject ??
                throw new InvalidOperationException($"{config.name} names no screen prefab to make a variant of.");
            string prefabPath = AssetDatabase.GetAssetPath(prefab);
            if (prefabPath.StartsWith(gameFolder + "/", StringComparison.Ordinal))
            {
                ListConfig(featureSet, config);
                return prefabPath;
            }

            string variantPath = Destination(prefabPath, AssetDatabase.GetAssetPath(source), gameFolder, "Prefabs");
            if (File.Exists(variantPath))
            {
                throw new InvalidOperationException($"{variantPath} already exists; point {config.name} at it.");
            }

            CreateFolders(Path.GetDirectoryName(variantPath)?.Replace('\\', '/'));
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try
            {
                PrefabUtility.SaveAsPrefabAsset(instance, variantPath);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }

            var serialized = new SerializedObject(config);
            serialized.FindProperty(field.Name).objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(variantPath);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            ListConfig(featureSet, config);
            AssetDatabase.SaveAssets();
            return variantPath;
        }

        /// <summary>
        /// Where the game's copy of <paramref name="assetPath"/> goes: <c>&lt;game&gt;/&lt;Scene&gt;/&lt;kind&gt;/&lt;Game&gt;&lt;Name&gt;</c>, the
        /// scene taken from <paramref name="ownerPath"/> (the config), <c>Shared</c> when it names none.
        /// </summary>
        internal static string Destination(string assetPath, string ownerPath, string gameFolder, string kind)
        {
            string game = Path.GetFileName(gameFolder);
            string scene = ownerPath.Split('/').FirstOrDefault(segment => Scenes.Contains(segment)) ?? "Shared";
            string file = Path.GetFileName(assetPath);
            if (!file.StartsWith(game, StringComparison.Ordinal))
            {
                file = game + file;
            }

            return $"{gameFolder}/{scene}/{kind}/{file}";
        }

        internal static FieldInfo PrefabField(ScriptableObject config)
        {
            for (Type type = config.GetType(); type != null && type != typeof(ScriptableObject); type = type.BaseType)
            {
                FieldInfo field = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic |
                        BindingFlags.DeclaredOnly)
                    .FirstOrDefault(candidate => candidate.FieldType == typeof(GameObject) &&
                        candidate.IsDefined(typeof(ScreenPrefabAttribute), false));
                if (field != null)
                {
                    return field;
                }
            }

            return null;
        }

        private static ScriptableObject GameConfigOf(GameFeatureSet featureSet, Type type)
        {
            SerializedProperty configs = new SerializedObject(featureSet).FindProperty("configs");
            for (int index = 0; index < configs.arraySize; index++)
            {
                if (configs.GetArrayElementAtIndex(index).objectReferenceValue is ScriptableObject listed &&
                    listed.GetType() == type)
                {
                    return listed;
                }
            }

            return null;
        }

        private static ScriptableObject CopyConfig(ScriptableObject source, string gameFolder, string game)
        {
            string sourcePath = AssetDatabase.GetAssetPath(source);
            string target = Destination(sourcePath, sourcePath, gameFolder, "Configs");
            if (File.Exists(target))
            {
                throw new InvalidOperationException($"{target} already exists; list it in {game}'s feature set configs.");
            }

            CreateFolders(Path.GetDirectoryName(target)?.Replace('\\', '/'));
            if (!AssetDatabase.CopyAsset(sourcePath, target))
            {
                throw new InvalidOperationException($"Could not copy {sourcePath} to {target}.");
            }

            return AssetDatabase.LoadAssetAtPath<ScriptableObject>(target);
        }

        private static void ListConfig(GameFeatureSet featureSet, ScriptableObject config)
        {
            var serialized = new SerializedObject(featureSet);
            SerializedProperty configs = serialized.FindProperty("configs");
            for (int index = 0; index < configs.arraySize; index++)
            {
                if (configs.GetArrayElementAtIndex(index).objectReferenceValue == config)
                {
                    return;
                }
            }

            configs.arraySize++;
            configs.GetArrayElementAtIndex(configs.arraySize - 1).objectReferenceValue = config;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateFolders(string folder)
        {
            if (string.IsNullOrEmpty(folder) || AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            CreateFolders(Path.GetDirectoryName(folder)?.Replace('\\', '/'));
            AssetDatabase.CreateFolder(Path.GetDirectoryName(folder)?.Replace('\\', '/'), Path.GetFileName(folder));
        }
    }
}
