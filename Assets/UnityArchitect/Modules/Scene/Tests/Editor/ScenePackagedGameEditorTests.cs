using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Scene.Editor;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Scene.Tests
{
    public sealed class ScenePackagedGameEditorTests
    {
        [TestCase(PackageSource.Registry)]
        [TestCase(PackageSource.Git)]
        [TestCase(PackageSource.LocalTarball)]
        [TestCase(PackageSource.BuiltIn)]
        public void IsReadOnlySource_WhenUnityKeepsThePackageImmutable_IsTrue(PackageSource source)
        {
            Assert.That(SceneCatalogEditorUtility.IsReadOnlySource(source), Is.True);
        }

        [TestCase(PackageSource.Embedded)]
        [TestCase(PackageSource.Local)]
        public void IsReadOnlySource_WhenThePackageIsEditable_IsFalse(PackageSource source)
        {
            Assert.That(SceneCatalogEditorUtility.IsReadOnlySource(source), Is.False);
        }

        [Test]
        public void IsReadOnlySource_WhenTheSceneIsInAssets_IsFalse()
        {
            Assert.That(SceneCatalogEditorUtility.IsReadOnlySource(null), Is.False);
        }

        [Test]
        public void IsReadOnlyScene_WhenTheSceneIsInAssets_IsFalse()
        {
            Assert.That(SceneCatalogEditorUtility.IsReadOnlyScene("Assets/Scenes/Example.unity"), Is.False);
        }

        [TestCase("Packages/com.example.shell/Scenes/Menu.unity", true, ExpectedResult = true)]
        [TestCase("", false, ExpectedResult = false)]
        [TestCase("Assets/Scenes/Sandbox.unity", false, ExpectedResult = false)]
        public bool ShouldPlayThroughBootstrap_ForCatalogScenesOnly(string activePath, bool isCatalogScene)
        {
            return SceneCatalogPlayModeCoordinator.ShouldPlayThroughBootstrap(activePath, isCatalogScene);
        }

        [Test]
        public void BootstrapOverride_StartsAtBootstrap_AndRestoresThePreviousStartScene()
        {
            SceneAsset bootstrap = SceneCatalogEditorUtility.FindBootstrapScene(out string _);
            Assume.That(bootstrap, Is.Not.Null, "This project has no enabled Bootstrap scene.");
            SceneAsset previous = EditorSceneManager.playModeStartScene;
            try
            {
                Assert.That(SceneCatalogPlayModeCoordinator.TryApplyBootstrapOverride(false), Is.True);
                Assert.That(EditorSceneManager.playModeStartScene, Is.EqualTo(bootstrap));
            }
            finally
            {
                SceneCatalogPlayModeCoordinator.RestorePreviousStartScene();
            }

            Assert.That(EditorSceneManager.playModeStartScene, Is.EqualTo(previous));
        }

        [Test]
        public void GetProjectScenes_AddsTheProjectScenesAfterTheCatalogOnce()
        {
            GameScene menu = ScriptableObject.CreateInstance<GameScene>();
            GameScene gameMenu = ScriptableObject.CreateInstance<GameScene>();
            SceneCatalog catalog = ScriptableObject.CreateInstance<SceneCatalog>();
            var serialized = new SerializedObject(catalog);
            SerializedProperty scenes = serialized.FindProperty("scenes");
            scenes.arraySize = 1;
            scenes.GetArrayElementAtIndex(0).objectReferenceValue = menu;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Func<IReadOnlyList<GameScene>> previous = SceneCatalogEditorUtility.ProjectSceneSource;
            try
            {
                SceneCatalogEditorUtility.ProjectSceneSource = () => new[] { menu, gameMenu };

                Assert.That(SceneCatalogEditorUtility.GetProjectScenes(catalog), Is.EqualTo(new[] { menu, gameMenu }));
            }
            finally
            {
                SceneCatalogEditorUtility.ProjectSceneSource = previous;
                UnityEngine.Object.DestroyImmediate(catalog);
                UnityEngine.Object.DestroyImmediate(menu);
                UnityEngine.Object.DestroyImmediate(gameMenu);
            }
        }

        [Test]
        public void GetProjectScenes_WhenTheProjectScenesCannotBeRead_ShowsTheCatalogOnly()
        {
            Func<IReadOnlyList<GameScene>> previous = SceneCatalogEditorUtility.ProjectSceneSource;
            try
            {
                SceneCatalogEditorUtility.ProjectSceneSource = () => throw new InvalidOperationException("broken");
                UnityEngine.TestTools.LogAssert.Expect(LogType.Warning,
                    new System.Text.RegularExpressions.Regex("catalog only.*broken"));

                Assert.That(SceneCatalogEditorUtility.GetProjectScenes(null), Is.Empty);
            }
            finally
            {
                SceneCatalogEditorUtility.ProjectSceneSource = previous;
            }
        }
    }
}
