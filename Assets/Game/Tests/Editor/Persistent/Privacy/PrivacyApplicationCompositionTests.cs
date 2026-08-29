using System.Linq;
using System.Threading.Tasks;
using Game.Persistent;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Privacy;
using UnityArchitect.Systems.Privacy;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace Game.Tests.Persistent.Privacy
{
    public sealed class PrivacyApplicationCompositionTests
    {
        private const string PersistentScenePath =
            "Assets/Game/Scenes/Application/Persistent.unity";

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
                Assert.That(configuration.ConsentFlowEnabled, Is.False);
                Assert.That(configuration.ProviderFactory, Is.Not.Null);
                Assert.That(configuration.Catalog.Contains("analytics"), Is.True);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public async Task DisabledConsentFlow_WhenInitialized_AllowsCatalogPurpose()
        {
            PrivacyConfiguration configuration = FindConfiguration();
            var builder = new ApplicationBuilder();
            new UnityPrivacyModule(configuration)
                .ConfigureServices(builder.Services);

            using (IApplication application = builder.Build())
            {
                IPrivacyConsentService service = application.Services
                    .GetRequiredService<IPrivacyConsentService>();

                await service.InitializeAsync();

                Assert.That(
                    service.Current.State,
                    Is.EqualTo(PrivacyConsentServiceState.Ready));
                Assert.That(service.CanCollect("analytics"), Is.True);
                Assert.That(
                    service.Current.Records.Single().Status,
                    Is.EqualTo(PrivacyConsentStatus.NotRequired));
            }
        }

        private static PrivacyConfiguration FindConfiguration()
        {
            string[] guids = AssetDatabase.FindAssets(
                "t:PrivacyConfiguration",
                new[] { "Assets/Game/Configs/Services/Privacy" });

            Assert.That(guids, Has.Length.EqualTo(1));
            return AssetDatabase.LoadAssetAtPath<PrivacyConfiguration>(
                AssetDatabase.GUIDToAssetPath(guids[0]));
        }
    }
}
