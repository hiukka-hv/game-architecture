using System.Linq;
using Game.Persistent;
using Game.Tutorial;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Tutorial;
using UnityArchitect.Systems.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace Game.Tests.Tutorial
{
    public sealed class TutorialCompositionTests
    {
        private const string PersistentScenePath = "Assets/Game/Shell/Persistent/Scenes/Persistent.unity";
        private const string ConfigPath = "Assets/Game/Shell/Persistent/Configs/Services/Tutorial/TutorialConfig.asset";

        [Test]
        public void Config_WhenImported_HasACatalogAndAWiredOverlay()
        {
            var config = AssetDatabase.LoadAssetAtPath<TutorialConfig>(ConfigPath);

            Assert.That(config, Is.Not.Null, $"Missing asset '{ConfigPath}'.");
            Assert.DoesNotThrow(config.Validate);
            SerializedProperty field = new SerializedObject(config.OverlayPrefab).GetIterator();
            field.NextVisible(true);
            while (field.NextVisible(false))
            {
                // The separate tail is optional: without it the frame's own picture carries the tail.
                if (field.propertyType == SerializedPropertyType.ObjectReference && field.name != "m_Script" &&
                    field.name != "bubbleTail")
                {
                    Assert.That(field.objectReferenceValue, Is.Not.Null, field.name);
                }
            }

            Assert.That(config.OverlayPrefab.GetComponent<IUiScopeParticipant>(), Is.Not.Null,
                "the overlay's localized text needs a UI scope to be filled");
        }

        [Test]
        public void PersistentScene_WhenImported_OwnsTutorialAfterPlayerProgress()
        {
            UnityScene scene = EditorSceneManager.OpenPreviewScene(PersistentScenePath);
            try
            {
                TutorialServiceInstaller[] installers = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<TutorialServiceInstaller>(true)).ToArray();
                Assert.That(installers, Has.Length.EqualTo(1));
                Assert.That(installers[0].Dependencies, Is.EqualTo(new[] { typeof(PlayerProgressInstaller) }));
                Assert.That(new SerializedObject(installers[0]).FindProperty("configuration").objectReferenceValue,
                    Is.SameAs(AssetDatabase.LoadAssetAtPath<TutorialConfig>(ConfigPath)));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void ProgressStore_WithoutProgress_RemembersOnlyThisSession()
        {
            var store = new TutorialProgressStore(null, null);

            Assert.That(store.IsCompleted("intro"), Is.False);
            store.MarkCompleted("intro");
            Assert.That(store.IsCompleted("intro"), Is.True);
        }
    }
}
