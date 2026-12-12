using System.Linq;
using Game.Persistent;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Privacy;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace Game.Tests.Persistent.Privacy
{
    public sealed class PrivacyApplicationCompositionTests
    {
        private const string PersistentScenePath =
            "Assets/Game/Shell/Persistent/Scenes/Persistent.unity";

        [Test]
        public void PersistentScene_WhenImported_HasOneValidPrivacyInstaller()
        {
            UnityScene scene =
                EditorSceneManager.OpenPreviewScene(PersistentScenePath);

            try
            {
                PrivacyServiceInstaller installer = scene
                    .GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<
                        PrivacyServiceInstaller>(true))
                    .Single();
                SerializedObject serialized = new SerializedObject(installer);
                var configuration = serialized
                    .FindProperty("configuration")
                    .objectReferenceValue as PrivacyConfiguration;

                Assert.That(configuration, Is.Not.Null);
                Assert.DoesNotThrow(configuration.Validate);
                Assert.That(configuration.ConsentFlowEnabled, Is.True);
                Assert.That(configuration.ProviderFactory, Is.Not.Null);
                Assert.That(configuration.Catalog.Contains("analytics"), Is.True);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

    }
}
