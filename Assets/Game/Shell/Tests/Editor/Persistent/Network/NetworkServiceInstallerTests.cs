using System.Linq;
using Game.Persistent;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace Game.Tests.Persistent.Network
{
    public sealed class NetworkServiceInstallerTests
    {
        private const string PersistentScenePath =
            "Assets/Game/Shell/Persistent/Scenes/Persistent.unity";

        [Test]
        public void PersistentScene_WhenImported_AssignsValidatedNetworkConfig()
        {
            UnityScene scene =
                EditorSceneManager.OpenPreviewScene(PersistentScenePath);

            try
            {
                NetworkServiceInstaller installer = scene
                    .GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<
                        NetworkServiceInstaller>(true))
                    .Single();
                SerializedObject serialized = new SerializedObject(installer);
                Object config = serialized
                    .FindProperty("networkConfig")
                    .objectReferenceValue;

                Assert.That(config, Is.Not.Null);
                Assert.That(config.name, Is.EqualTo("NetworkConfig"));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}
