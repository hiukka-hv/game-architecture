using System.Linq;
using Game.Persistent;
using Game.Persistent.Analytics.Consent;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Analytics;
using UnityArchitect.Systems.Analytics;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace Game.Tests.Persistent.Analytics
{
    public sealed class AnalyticsServiceInstallerTests
    {
        private const string PersistentScenePath =
            "Assets/Game/Shell/Persistent/Scenes/Persistent.unity";

        [Test]
        public void ConfigureServices_WithoutProvider_InstallsNoAnalyticsAndAsksNoConsent()
        {
            UnityScene scene = EditorSceneManager.OpenPreviewScene(PersistentScenePath);
            var host = new GameObject(nameof(AnalyticsServiceInstallerTests));

            try
            {
                AnalyticsServiceInstaller shellInstaller = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<AnalyticsServiceInstaller>(true))
                    .Single();
                var installer = host.AddComponent<AnalyticsServiceInstaller>();
                EditorUtility.CopySerialized(shellInstaller, installer);
                Assert.That(new SerializedObject(installer).FindProperty("providerFactory").objectReferenceValue,
                    Is.Null, "the shell ships without an analytics provider");

                var services = new ServiceCollection();
                ((IModule)installer).ConfigureServices(services);

                using (IApplication app = new ApplicationBuilder().Build())
                using (IServiceScope scope = services.BuildScope(app.Services))
                {
                    Assert.That(scope.GetService<IAnalyticsService>(), Is.Null);
                    Assert.That(scope.GetRequiredService<IAnalyticsConsentRequirement>().IsEnabled, Is.False,
                        "a player is not asked to consent to analytics the game does not have");
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [TestCase(AnalyticsConsentMode.NeverAsk, true, false)]
        [TestCase(AnalyticsConsentMode.AlwaysAsk, true, true)]
        [TestCase(AnalyticsConsentMode.AlwaysAsk, false, false)]
        public void AsksForConsent_OnlyAlwaysAskWithAPurposeGatesCollection(
            AnalyticsConsentMode mode, bool hasPurpose, bool expected)
        {
            Assert.That(AnalyticsServiceInstaller.AsksForConsent(mode, hasPurpose), Is.EqualTo(expected));
        }
    }
}
