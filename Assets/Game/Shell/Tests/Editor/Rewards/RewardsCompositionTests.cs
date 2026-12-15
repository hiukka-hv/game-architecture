using System.Linq;
using Game.Persistent;
using Game.Rewards;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace Game.Tests.Rewards
{
    public sealed class RewardsCompositionTests
    {
        private const string PersistentScenePath = "Assets/Game/Shell/Persistent/Scenes/Persistent.unity";
        private const string IconPrefabPath = "Assets/Game/Shell/Persistent/Prefabs/Rewards/RewardFlyIcon.prefab";
        private const string ConfigPath = "Assets/Game/Shell/Persistent/Configs/Services/Rewards/RewardsConfig.asset";

        [Test]
        public void Config_WhenImported_ListsCoin()
        {
            var config = AssetDatabase.LoadAssetAtPath<RewardsConfig>(ConfigPath);

            Assert.That(config, Is.Not.Null, $"Missing asset '{ConfigPath}'.");
            Assert.DoesNotThrow(config.Validate);
            Assert.That(config.CurrencyIds, Does.Contain("coin"));
        }

        [Test]
        public void FlyIcon_IsThePrefabAndSortsAbovePopups()
        {
            var config = AssetDatabase.LoadAssetAtPath<RewardsConfig>(ConfigPath);
            Image icon = config.Presentation.Fly.iconPrefab;

            Assert.That(icon, Is.Not.Null, "Fly > Icon Prefab");
            Assert.That(AssetDatabase.GetAssetPath(icon), Is.EqualTo(IconPrefabPath));
            Assert.That(icon.raycastTarget, Is.False, "the icon never takes a tap");
            Canvas canvas = icon.GetComponent<Canvas>();
            Assert.That(canvas != null && canvas.overrideSorting, Is.True, "the icon sorts on its own canvas");
            Assert.That(canvas.sortingOrder, Is.InRange(101, 999), "above popups, below the level transition cover");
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
