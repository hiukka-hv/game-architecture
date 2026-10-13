using System;
using System.Collections.Generic;
using System.IO;
using Game.Bootstrap;
using Game.Configuration;
using Game.Flow;
using Game.Presentation;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityArchitect.GameFlow;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Platforms.Unity.Transition;
using Object = UnityEngine.Object;

namespace Game.Foundation.Editor
{
    public static class StarterAuthoring
    {
        private const string ConfigFolder = "Assets/Game/Configs";
        private const string SceneFolder = "Assets/Game/Scenes";
        private const string BootstrapPath = SceneFolder + "/Bootstrap.unity";
        private const string AddressablesFolder = AddressableAssetSettingsDefaultObject.kDefaultConfigFolder;

        [MenuItem("Tools/Foundation/Create Starter Scenes")]
        public static void Create()
        {
            Create(null);
        }

        internal static void Create(Action<string> checkpoint)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("Exit Play Mode before creating the starter.");
            }

            if (File.Exists(BootstrapPath) || Directory.Exists(ConfigFolder) || Directory.Exists(SceneFolder))
            {
                throw new InvalidOperationException("Starter assets already exist; edit them instead of regenerating.");
            }

            if (Directory.Exists(AddressablesFolder) ||
                EditorBuildSettings.TryGetConfigObject<Object>(
                    AddressableAssetSettingsDefaultObject.kDefaultConfigObjectName, out _) ||
                EditorBuildSettings.TryGetConfigObject<Object>(
                    AddressableAssetSettingsDefaultObject.kDefaultConfigAssetName, out _))
            {
                throw new InvalidOperationException("Starter creation requires a fresh Addressables setup.");
            }

            for (int index = 0; index < SceneManager.sceneCount; index++)
            {
                if (SceneManager.GetSceneAt(index).isDirty)
                {
                    throw new InvalidOperationException("Save open scenes before creating the starter.");
                }
            }

            SceneSetup[] previousScenes = EditorSceneManager.GetSceneManagerSetup();
            EditorBuildSettingsScene[] previousBuildScenes = EditorBuildSettings.scenes;
            try
            {
                CreateAssets(checkpoint);
            }
            catch (Exception failure)
            {
                try
                {
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                    EditorBuildSettings.RemoveConfigObject(
                        AddressableAssetSettingsDefaultObject.kDefaultConfigObjectName);
                    // All three roots were absent at preflight and belong only to this attempt.
                    foreach (string path in new[] { SceneFolder, ConfigFolder, AddressablesFolder })
                    {
                        if (Directory.Exists(path) && !AssetDatabase.DeleteAsset(path))
                        {
                            throw new IOException("Could not roll back starter asset root: " + path);
                        }
                    }

                    EditorBuildSettings.scenes = previousBuildScenes;
                    bool canRestore = previousScenes.Length > 0;
                    foreach (SceneSetup setup in previousScenes)
                    {
                        canRestore &= !string.IsNullOrEmpty(setup.path);
                    }

                    if (canRestore)
                    {
                        EditorSceneManager.RestoreSceneManagerSetup(previousScenes);
                    }

                    AssetDatabase.SaveAssets();
                }
                catch (Exception cleanupFailure)
                {
                    throw new AggregateException("Starter creation and rollback failed; preserve partial assets.",
                        failure, cleanupFailure);
                }

                throw;
            }
        }

        private static void CreateAssets(Action<string> checkpoint)
        {
            Directory.CreateDirectory(ConfigFolder);
            Directory.CreateDirectory(SceneFolder);
            AssetDatabase.Refresh();
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
            List<GameScene> scenes = new List<GameScene>();
            foreach (string name in new[] { "Persistent", "Presentation", "Entry" })
            {
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                GameObject root = new GameObject(name + "Root", typeof(UnitySceneRoot));
                if (name != "Entry")
                {
                    root.AddComponent<UnitySharedSceneServiceScope>();
                }

                if (name == "Entry")
                {
                    CreateLabel(root.transform, Application.productName, false);
                }

                string path = SceneFolder + "/" + name + ".unity";
                SaveScene(scene, path);
                checkpoint?.Invoke("scene-saved");
                AddressableAssetEntry entry = settings.CreateOrMoveEntry(
                    AssetDatabase.AssetPathToGUID(path), settings.DefaultGroup);
                entry.address = "scenes/" + name.ToLowerInvariant();
                GameScene descriptor = CreateAsset<GameScene>(name + "Scene");
                SetString(descriptor, "id", name.ToLowerInvariant());
                SetString(descriptor, "address", entry.address);
                SetBool(descriptor, "persistent", name != "Entry");
                scenes.Add(descriptor);
                AssetDatabase.SaveAssets();
            }

            Scene bootstrap = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // NewScene can unload otherwise-unreferenced assets. Reacquire persisted descriptors.
            scenes.Clear();
            foreach (string name in new[] { "Persistent", "Presentation", "Entry" })
            {
                scenes.Add(AssetDatabase.LoadAssetAtPath<GameScene>(ConfigFolder + "/" + name + "Scene.asset"));
            }

            SceneCatalog catalog = CreateAsset<SceneCatalog>("SceneCatalog");
            SetArray(catalog, "scenes", scenes.ToArray());
            GameFlowPipelineConfig pipeline = CreateAsset<GameFlowPipelineConfig>("StartupPipeline");
            List<GameFlowStep> steps = new List<GameFlowStep>();
            foreach (GameScene scene in scenes)
            {
                LoadSceneGameFlowStep load = CreateAsset<LoadSceneGameFlowStep>("Load" + scene.name);
                SetReference(load, "scene", scene);
                SetBool(load, "activateOnLoad", true);
                steps.Add(load);
                PrepareSceneGameFlowStep prepare = CreateAsset<PrepareSceneGameFlowStep>("Prepare" + scene.name);
                SetReference(prepare, "scene", scene);
                SetBool(prepare, "setAsActiveScene", scene == scenes[scenes.Count - 1]);
                steps.Add(prepare);
            }

            steps.Add(CreateAsset<RevealEntryGameFlowStep>("RevealEntry"));
            SerializedObject serializedPipeline = new SerializedObject(pipeline);
            SerializedProperty phases = serializedPipeline.FindProperty("phases");
            phases.arraySize = 1;
            SerializedProperty phase = phases.GetArrayElementAtIndex(0);
            phase.FindPropertyRelative("name").stringValue = "Startup";
            SerializedProperty phaseSteps = phase.FindPropertyRelative("steps");
            phaseSteps.arraySize = steps.Count;
            for (int index = 0; index < steps.Count; index++)
            {
                phaseSteps.GetArrayElementAtIndex(index).objectReferenceValue = steps[index];
            }

            serializedPipeline.ApplyModifiedPropertiesWithoutUndo();
            pipeline.Validate();
            GameObject host = new GameObject("Application", typeof(GameApplicationCompositionRoot),
                typeof(GameFlowRunner), typeof(UnityApplicationBootstrap));
            Text label = CreateLabel(host.transform, Application.productName, true);
            GameObject overlay = label.canvas.gameObject;
            CanvasGroup group = overlay.AddComponent<CanvasGroup>();
            group.alpha = 1f;
            UnityCanvasGroupFadeTransitionVisual visual = overlay.AddComponent<UnityCanvasGroupFadeTransitionVisual>();
            UnityTransitionInputBlocker blocker = overlay.AddComponent<UnityTransitionInputBlocker>();
            SetReference(visual, "canvasGroup", group);
            SetReference(blocker, "canvasGroup", group);
            UnityTransitionSetup transition = host.AddComponent<UnityTransitionSetup>();
            SetReference(transition, "transitionVisual", visual);
            SetReference(transition, "inputBlocker", blocker);
            SetReference(transition, "transitionConfig", CreateAsset<TransitionConfig>("TransitionConfig"));
            StartupProgressView progress = overlay.AddComponent<StartupProgressView>();
            SetReference(progress, "label", label);
            GameApplicationCompositionRoot composition = host.GetComponent<GameApplicationCompositionRoot>();
            SetReference(composition, "runtimeConfig", CreateAsset<GameRuntimeConfig>("GameRuntimeConfig"));
            SetReference(composition, "sceneCatalog", catalog);
            SetReference(composition, "pipeline", pipeline);
            SetReference(composition, "transition", transition);
            checkpoint?.Invoke("before-bootstrap-save");
            SaveScene(bootstrap, BootstrapPath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(BootstrapPath, true) };
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            Debug.Log("[FoundationStarter] Assets created. Open Bootstrap and press Play.");
        }

        private static void SaveScene(Scene scene, string path)
        {
            if (!EditorSceneManager.SaveScene(scene, path))
            {
                throw new IOException("Could not save starter scene: " + path);
            }
        }

        private static T CreateAsset<T>(string name) where T : ScriptableObject
        {
            T asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, ConfigFolder + "/" + name + ".asset");
            return asset;
        }

        private static Text CreateLabel(Transform parent, string text, bool blocksInput)
        {
            GameObject canvasObject = new GameObject(
                "Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(parent, false);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = blocksInput ? short.MaxValue : 0;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(720f, 1280f);
            GameObject panel = new GameObject("Background", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(canvasObject.transform, false);
            Stretch(panel.GetComponent<RectTransform>());
            panel.GetComponent<Image>().color = new Color(0.04f, 0.05f, 0.08f, 1f);
            panel.GetComponent<Image>().raycastTarget = blocksInput;
            GameObject labelObject = new GameObject("Title", typeof(RectTransform), typeof(Text));
            labelObject.transform.SetParent(panel.transform, false);
            Stretch(labelObject.GetComponent<RectTransform>());
            Text label = labelObject.GetComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 32;
            label.alignment = TextAnchor.MiddleCenter;
            label.text = text;
            label.raycastTarget = false;
            return label;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void SetReference(Object owner, string field, Object value)
        {
            SerializedObject serialized = new SerializedObject(owner);
            serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetString(Object owner, string field, string value)
        {
            SerializedObject serialized = new SerializedObject(owner);
            serialized.FindProperty(field).stringValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetBool(Object owner, string field, bool value)
        {
            SerializedObject serialized = new SerializedObject(owner);
            serialized.FindProperty(field).boolValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(Object owner, string field, Object[] values)
        {
            SerializedObject serialized = new SerializedObject(owner);
            SerializedProperty array = serialized.FindProperty(field);
            array.arraySize = values.Length;
            for (int index = 0; index < values.Length; index++)
            {
                array.GetArrayElementAtIndex(index).objectReferenceValue = values[index];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
