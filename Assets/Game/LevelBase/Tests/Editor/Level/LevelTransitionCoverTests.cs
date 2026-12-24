using Game.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests.Gameplay
{
    public sealed class LevelTransitionCoverTests
    {
        private const string PrefabPath = "Assets/Game/LevelBase/Gameplay/Level/Prefabs/LevelTransitionFade.prefab";

        private GameObject _scene;

        [TearDown]
        public void TearDown()
        {
            if (_scene != null)
            {
                Object.DestroyImmediate(_scene);
            }
        }

        [Test]
        public void Cover_IsMadeOncePerVisitAndDestroyedWithIt()
        {
            _scene = new GameObject("Scene");
            var context = _scene.AddComponent<GameplaySceneContext>();
            var prefab = AssetDatabase.LoadAssetAtPath<LevelTransitionFade>(PrefabPath);
            var cover = new LevelTransitionCover();

            cover.Create(prefab, context);
            LevelTransitionFade made = Object.FindAnyObjectByType<LevelTransitionFade>();
            Assert.That(made, Is.Not.Null);
            Assert.That(made.gameObject.scene, Is.EqualTo(_scene.scene));

            cover.Destroy();
            Assert.That(made == null, Is.True);
        }

        [Test]
        public void Cover_WithoutAPrefabOrSceneMakesNothing()
        {
            _scene = new GameObject("Scene");
            var cover = new LevelTransitionCover();

            cover.Create(null, _scene.AddComponent<GameplaySceneContext>());
            cover.Create(AssetDatabase.LoadAssetAtPath<LevelTransitionFade>(PrefabPath), null);

            Assert.That(Object.FindAnyObjectByType<LevelTransitionFade>(), Is.Null);
            cover.Destroy();
        }
    }
}
