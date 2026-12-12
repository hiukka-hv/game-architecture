using System;
using System.Linq;
using System.Reflection;
using Game.Flow;
using Game.Persistent;
using Game.Persistent.IAP;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.Platforms.Unity.IAP;
using UnityArchitect.Systems.IAP;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace Game.Tests.Persistent.IAP
{
    public sealed class IAPApplicationCompositionTests
    {
        private const string PersistentScenePath =
            "Assets/Game/Shell/Persistent/Scenes/Persistent.unity";
        private const string CatalogPath =
            "Assets/Game/Shell/Persistent/Configs/Services/IAP/IAPCatalog.asset";
        private const string ConfigurationPath =
            "Assets/Game/Shell/Persistent/Configs/Services/IAP/IAPConfiguration.asset";
        private const string ProcessorPath =
            "Assets/Game/Shell/Persistent/Configs/Services/IAP/" +
            "GameIAPPurchaseProcessor.asset";
        private const string StepPath =
            "Assets/Game/Shell/Shared/Configs/Flow/Steps/" +
            "InitializeIAPGameFlowStep.asset";

        [Test]
        public void Assets_WhenImported_ResolveConfiguredNonConsumableProduct()
        {
            IAPCatalog catalog = Load<IAPCatalog>(CatalogPath);
            IAPConfiguration configuration =
                Load<IAPConfiguration>(ConfigurationPath);
            GameIAPPurchaseProcessorFactory processor =
                Load<GameIAPPurchaseProcessorFactory>(ProcessorPath);

            Assert.DoesNotThrow(catalog.Validate);
            Assert.DoesNotThrow(configuration.Validate);
            Assert.DoesNotThrow(processor.Validate);
            Assert.That(configuration.Catalog, Is.SameAs(catalog));
            Assert.That(
                configuration.PurchaseProcessorFactory,
                Is.SameAs(processor));
            Assert.That(configuration.UseServerToServerVerification, Is.False);
            Assert.That(catalog.Entries, Is.Not.Empty);
            SerializedObject serialized = new SerializedObject(processor);
            string productId = serialized.FindProperty("entitlementProduct")
                .FindPropertyRelative("productId").stringValue;
            Assert.That(productId, Is.Not.Empty);
            IAPCatalogEntry product = catalog.Entries.Single(
                entry => string.Equals(entry.Id, productId, StringComparison.Ordinal));
            Assert.That(product.ProductType, Is.EqualTo(
                IAPProductType.NonConsumable));
            Assert.That(product.GooglePlayId, Is.Empty);
            Assert.That(product.AppleAppStoreId, Is.Empty);

            Assert.That(
                serialized.FindProperty("saveKey").stringValue,
                Is.EqualTo("iap_entitlement"));
        }

        [Test]
        public void PurchaseProcessor_SaveKeyUsesSharedSaveKeyDrawer()
        {
            FieldInfo field = typeof(GameIAPPurchaseProcessorFactory)
                .GetField(
                    "saveKey",
                    BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(field, Is.Not.Null);
            Assert.That(
                field.CustomAttributes.Any(
                    attribute => string.Equals(
                        attribute.AttributeType.FullName,
                        "UnityArchitect.Platforms.Unity.Save." +
                        "SaveKeyAttribute",
                        StringComparison.Ordinal)),
                Is.True);
        }

        [Test]
        public void PersistentScene_WhenImported_OwnsIAPAfterSave()
        {
            UnityScene scene =
                EditorSceneManager.OpenPreviewScene(PersistentScenePath);
            try
            {
                IAPServiceInstaller installer = FindSingle<IAPServiceInstaller>(
                    scene);
                Assert.That(
                    installer.Dependencies,
                    Is.EqualTo(new[] { typeof(SaveServiceInstaller) }));
                SerializedObject serialized = new SerializedObject(installer);
                Assert.That(
                    serialized.FindProperty("configuration")
                        .objectReferenceValue,
                    Is.SameAs(Load<IAPConfiguration>(ConfigurationPath)));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void StartupStep_WhenImported_IsBoundedRetryThenContinue()
        {
            InitializeIAPGameFlowStep step =
                Load<InitializeIAPGameFlowStep>(StepPath);
            SerializedObject serialized = new SerializedObject(step);
            Assert.That(
                serialized.FindProperty("failureMode").enumValueIndex,
                Is.EqualTo((int)GameFlowFailureMode.RetryThenContinue));
            Assert.That(
                serialized.FindProperty("maxRetryCount").intValue,
                Is.EqualTo(1));
            Assert.That(
                serialized.FindProperty("timeoutSeconds").floatValue,
                Is.EqualTo(10f));
        }

        private static T FindSingle<T>(UnityScene scene)
            where T : Component
        {
            T[] values = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<T>(true))
                .ToArray();
            Assert.That(values, Has.Length.EqualTo(1));
            return values[0];
        }

        private static T Load<T>(string path)
            where T : UnityEngine.Object
        {
            T value = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.That(value, Is.Not.Null, $"Missing asset '{path}'.");
            return value;
        }
    }
}
