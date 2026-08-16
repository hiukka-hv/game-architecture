using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Privacy;

namespace UnityArchitect.Platforms.Unity.Privacy.Editor.Tests
{
    [TestFixture]
    public sealed class PrivacyConfigurationTests
    {
        private readonly List<UnityEngine.Object> _created =
            new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int index = _created.Count - 1; index >= 0; index--)
            {
                UnityEngine.Object.DestroyImmediate(_created[index]);
            }

            _created.Clear();
        }

        [Test]
        public void DisabledConfigurationDoesNotRequireProvider()
        {
            PrivacyConsentCatalog catalog = CreateCatalog();
            PrivacyConfiguration configuration = CreateConfiguration(
                false,
                catalog,
                null);

            Assert.DoesNotThrow(configuration.Validate);
        }

        [Test]
        public void EnabledConfigurationRequiresProvider()
        {
            PrivacyConsentCatalog catalog = CreateCatalog();
            PrivacyConfiguration configuration = CreateConfiguration(
                true,
                catalog,
                null);

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(configuration.Validate);
            StringAssert.Contains("requires a provider", exception.Message);
        }

        [Test]
        public void EnabledConfigurationValidatesProviderCoverage()
        {
            PrivacyConsentCatalog catalog = CreateCatalog();
            TestPrivacyManagerProvider provider = Track(
                ScriptableObject.CreateInstance<
                    TestPrivacyManagerProvider>());
            provider.PurposeId =
                PrivacyManagerEditorUtility.DefaultAdsPurposeId;
            PrivacyConfiguration configuration = CreateConfiguration(
                true,
                catalog,
                provider);

            Assert.DoesNotThrow(configuration.Validate);
        }

        [Test]
        public async Task DisabledProviderResolvesPurposesAsNotRequired()
        {
            PrivacyConsentCatalog catalog = CreateCatalog();
            Type providerType = typeof(PrivacyConfiguration).Assembly.GetType(
                "UnityArchitect.Platforms.Unity.Privacy." +
                "DisabledPrivacyConsentProvider",
                true);
            using var provider = (IPrivacyConsentProvider)
                Activator.CreateInstance(providerType, true);

            await provider.InitializeAsync(catalog.GetPurposes());

            Assert.That(provider.Current.IsInitialized, Is.True);
            Assert.That(provider.Current.IsDegraded, Is.False);
            Assert.That(provider.Current.Records, Has.Count.EqualTo(1));
            Assert.That(
                provider.Current.Records[0].Status,
                Is.EqualTo(PrivacyConsentStatus.NotRequired));
        }

        private PrivacyConsentCatalog CreateCatalog()
        {
            PrivacyConsentCatalog catalog = Track(
                ScriptableObject.CreateInstance<PrivacyConsentCatalog>());
            PrivacyManagerEditorUtility.InitializeCatalog(catalog);
            return catalog;
        }

        private PrivacyConfiguration CreateConfiguration(
            bool enabled,
            PrivacyConsentCatalog catalog,
            UnityPrivacyConsentProviderFactoryAsset provider)
        {
            PrivacyConfiguration configuration = Track(
                ScriptableObject.CreateInstance<PrivacyConfiguration>());
            var serialized = new SerializedObject(configuration);
            serialized.FindProperty("consentFlowEnabled").boolValue = enabled;
            serialized.FindProperty("catalog").objectReferenceValue = catalog;
            serialized.FindProperty("providerFactory").objectReferenceValue =
                provider;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return configuration;
        }

        private T Track<T>(T value)
            where T : UnityEngine.Object
        {
            _created.Add(value);
            return value;
        }
    }
}
