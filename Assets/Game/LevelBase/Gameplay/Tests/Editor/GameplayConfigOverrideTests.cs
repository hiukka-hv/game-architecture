using System.Linq;
using System.Reflection;
using Game.Bootstrap;
using Game.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Advertising;
using UnityArchitect.Platforms.Unity.RemoteConfig;

namespace Game.Tests.Gameplay
{
    public sealed class GameplayConfigOverrideTests
    {
        private const string FeatureSetPath =
            "Assets/Game/LevelBase/Gameplay/Resources/GameFeatures/GameplayFeatureSet.asset";

        // The shell ships without providers; the template supplies its ads, analytics and remote config source.
        [Test]
        public void FeatureSet_WhenImported_SuppliesAdsAnalyticsAndRemoteConfigProviders()
        {
            var configs = new SerializedObject(AssetDatabase.LoadAssetAtPath<GameFeatureSet>(FeatureSetPath))
                .FindProperty("configs");
            ScriptableObject[] supplied = Enumerable.Range(0, configs.arraySize)
                .Select(index => (ScriptableObject)configs.GetArrayElementAtIndex(index).objectReferenceValue)
                .ToArray();

            AdvertisingConfiguration ads = supplied.OfType<AdvertisingConfiguration>().Single();
            Assert.DoesNotThrow(ads.Validate);
            Assert.That(supplied.Count(config => IsA(config.GetType(), "UnityAnalyticsProviderFactoryAsset")),
                Is.EqualTo(1));
            Assert.That(supplied.OfType<RemoteConfigConfig>().Single().Source, Is.Not.Null);
        }

        private static bool IsA(System.Type type, string baseName) =>
            type != null && (type.Name == baseName || IsA(type.BaseType, baseName));

        // A game keeps its own GameplayConfig in its project folder; the template's installer must use it.
        [Test]
        public void Prepare_WithASuppliedGameplayConfig_UsesItInPlaceOfTheSerializedOne()
        {
            GameplayConfig own = ScriptableObject.CreateInstance<GameplayConfig>();
            GameplayConfig supplied = ScriptableObject.CreateInstance<GameplayConfig>();
            GameObject host = new GameObject("installer");
            try
            {
                GameplayFeatureInstaller installer = host.AddComponent<GameplayFeatureInstaller>();
                SetReference(installer, "gameplayConfig", own);

                installer.Prepare(GameFeatureContent.Combine(new[] { SetSupplying(supplied) }));
                Assert.That(ConfigOf(installer), Is.SameAs(supplied));

                installer.Prepare(GameFeatureContent.Combine(new GameFeatureSet[0]));
                Assert.That(ConfigOf(installer), Is.SameAs(own), "Without a supplied config it keeps its own.");
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(own);
                Object.DestroyImmediate(supplied);
            }
        }

        private static GameFeatureSet SetSupplying(ScriptableObject config)
        {
            GameFeatureSet featureSet = ScriptableObject.CreateInstance<GameFeatureSet>();
            featureSet.name = "game";
            var serialized = new SerializedObject(featureSet);
            SerializedProperty configs = serialized.FindProperty("configs");
            configs.arraySize = 1;
            configs.GetArrayElementAtIndex(0).objectReferenceValue = config;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return featureSet;
        }

        private static void SetReference(Object owner, string field, Object value)
        {
            var serialized = new SerializedObject(owner);
            serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameplayConfig ConfigOf(GameplayFeatureInstaller installer) =>
            (GameplayConfig)typeof(GameplayFeatureInstaller)
                .GetProperty("Config", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(installer);
    }
}
