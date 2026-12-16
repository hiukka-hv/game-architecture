using System.Threading;
using System.Threading.Tasks;
using Game.Bootstrap;
using Game.Gameplay;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityEditor;
using UnityEngine;

namespace Game.Tests.Gameplay
{
    /// <summary>The services the template lets a game replace are registered through their interfaces.</summary>
    public sealed class GameplayReplaceableServicesTests
    {
        private const string ConfigPath = "Assets/Game/LevelBase/Gameplay/Configs/Settings/GameplayConfig.asset";

        [Test]
        public void Install_RegistersTheReplaceableServicesByInterface_SoAGameCanReplaceThem()
        {
            var host = new GameObject("installer");
            try
            {
                GameplayFeatureInstaller installer = host.AddComponent<GameplayFeatureInstaller>();
                var serialized = new SerializedObject(installer);
                serialized.FindProperty("gameplayConfig").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<GameplayConfig>(ConfigPath);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                installer.Prepare(GameFeatureContent.Combine(new GameFeatureSet[0]));
                var builder = new ApplicationBuilder();
                installer.Install(builder, new UnityApplicationContext(host, host.transform, true));

                var interstitial = new GameInterstitial();
                Assert.DoesNotThrow(() => builder.Services.ReplaceSingleton<ILevelWinInterstitial>(interstitial));
                Assert.DoesNotThrow(() => builder.Services.ReplaceSingleton<ILevelWinRewards>(
                    provider => null));
                Assert.DoesNotThrow(() => builder.Services.ReplaceSingleton<ILevelAnalytics>(
                    provider => null));
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        private sealed class GameInterstitial : ILevelWinInterstitial
        {
            public Task ShowAfterWinAsync(int levelNumber, CancellationToken cancellationToken) => Task.CompletedTask;
        }
    }
}
