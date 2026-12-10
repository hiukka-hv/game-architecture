using System.Linq;
using Game.Persistent;
using Game.Rewards;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace Game.Tests.Rewards
{
    public sealed class RewardsCompositionTests
    {
        private const string PersistentScenePath = "Assets/Game/Scenes/Application/Persistent.unity";
        private const string ConfigPath = "Assets/Game/Configs/Services/Rewards/RewardsConfig.asset";

        [Test]
        public void Config_WhenImported_ListsCoin()
        {
            var config = AssetDatabase.LoadAssetAtPath<RewardsConfig>(ConfigPath);

            Assert.That(config, Is.Not.Null, $"Missing asset '{ConfigPath}'.");
            Assert.DoesNotThrow(config.Validate);
            Assert.That(config.CurrencyIds, Does.Contain("coin"));
        }

        [Test]
        public void PersistentScene_WhenImported_OwnsRewardsAfterPlayerProgress()
        {
            UnityScene scene = EditorSceneManager.OpenPreviewScene(PersistentScenePath);
            try
            {
                RewardsServiceInstaller[] installers = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<RewardsServiceInstaller>(true)).ToArray();
                Assert.That(installers, Has.Length.EqualTo(1));
                Assert.That(installers[0].Dependencies, Is.EqualTo(new[] { typeof(PlayerProgressInstaller) }));
                Assert.That(new SerializedObject(installers[0]).FindProperty("configuration").objectReferenceValue,
                    Is.SameAs(AssetDatabase.LoadAssetAtPath<RewardsConfig>(ConfigPath)));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}
