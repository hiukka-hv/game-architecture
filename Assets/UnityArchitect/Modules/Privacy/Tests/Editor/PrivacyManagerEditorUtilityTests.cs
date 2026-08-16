using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Privacy;

namespace UnityArchitect.Platforms.Unity.Privacy.Editor.Tests
{
    [TestFixture]
    public sealed class PrivacyManagerEditorUtilityTests
    {
        private readonly List<UnityEngine.Object> _created =
            new List<UnityEngine.Object>();
        private readonly List<string> _createdAssetPaths =
            new List<string>();

        [TearDown]
        public void TearDown()
        {
            for (int index = _createdAssetPaths.Count - 1;
                 index >= 0;
                 index--)
            {
                AssetDatabase.DeleteAsset(_createdAssetPaths[index]);
            }

            _createdAssetPaths.Clear();

            for (int index = _created.Count - 1; index >= 0; index--)
            {
                UnityEngine.Object.DestroyImmediate(_created[index]);
            }

            _created.Clear();
            PrivacyManagerEditorUtility.InvalidateProjectStateCache();
        }

        [Test]
        public void InitializeCatalogCreatesDefaultAdsPurpose()
        {
            PrivacyConsentCatalog catalog = Track(
                ScriptableObject.CreateInstance<PrivacyConsentCatalog>());

            PrivacyManagerEditorUtility.InitializeCatalog(catalog);

            Assert.AreEqual(1, catalog.Purposes.Count);
            Assert.That(
                catalog.Purposes[0].Id,
                Is.EqualTo(
                    PrivacyManagerEditorUtility.DefaultAdsPurposeId));
            Assert.DoesNotThrow(catalog.Validate);
        }

        [Test]
        public void ValidateConfigurationAcceptsExactPurposeCoverage()
        {
            PrivacyConsentCatalog catalog = Track(
                ScriptableObject.CreateInstance<PrivacyConsentCatalog>());
            PrivacyManagerEditorUtility.InitializeCatalog(catalog);
            TestPrivacyManagerProvider provider = Track(
                ScriptableObject.CreateInstance<
                    TestPrivacyManagerProvider>());
            provider.PurposeId =
                PrivacyManagerEditorUtility.DefaultAdsPurposeId;

            string[] errors =
                PrivacyManagerEditorUtility.ValidateConfiguration(
                    catalog,
                    provider);

            Assert.That(errors, Is.Empty);
        }

        [Test]
        public void ValidateConfigurationReportsUnownedCatalogPurpose()
        {
            PrivacyConsentCatalog catalog = Track(
                ScriptableObject.CreateInstance<PrivacyConsentCatalog>());
            PrivacyManagerEditorUtility.InitializeCatalog(catalog);
            TestPrivacyManagerProvider provider = Track(
                ScriptableObject.CreateInstance<
                    TestPrivacyManagerProvider>());
            provider.PurposeId = "analytics";

            string[] errors =
                PrivacyManagerEditorUtility.ValidateConfiguration(
                    catalog,
                    provider);

            Assert.That(errors, Has.Length.EqualTo(1));
            StringAssert.Contains(
                "missing from catalog",
                errors[0]);
        }

        [Test]
        public void ProviderDisplayNameRemovesFactorySuffix()
        {
            Assert.That(
                PrivacyManagerEditorUtility.CreateProviderDisplayName(
                    typeof(TestPrivacyManagerProvider)),
                Is.EqualTo("Test Privacy Manager Provider"));
        }

        [Test]
        public void ProviderDiscoveryExcludesTestAssemblies()
        {
            PrivacyManagerEditorUtility.ProviderOption[] options =
                PrivacyManagerEditorUtility.GetProviderOptions();

            for (int index = 0; index < options.Length; index++)
            {
                Assert.That(
                    options[index].Type,
                    Is.Not.EqualTo(typeof(TestPrivacyManagerProvider)));
            }
        }

        [Test]
        public void BasicProviderDiscoveryHidesCompositeConfiguration()
        {
            PrivacyManagerEditorUtility.ProviderOption[] basic =
                PrivacyManagerEditorUtility.GetProviderOptions();
            PrivacyManagerEditorUtility.ProviderOption[] advanced =
                PrivacyManagerEditorUtility.GetProviderOptions(
                    includeAdvanced: true);

            Assert.That(
                Array.Exists(
                    basic,
                    option => option.Type == typeof(
                        CompositePrivacyConsentProviderFactoryAsset)),
                Is.False);
            Assert.That(
                Array.Exists(
                    advanced,
                    option => option.Type == typeof(
                        CompositePrivacyConsentProviderFactoryAsset)),
                Is.True);
        }

        [Test]
        public void SceneReferenceDiscoveryCachesUntilInvalidated()
        {
            PrivacyConsentCatalog catalog = Track(
                ScriptableObject.CreateInstance<PrivacyConsentCatalog>());
            PrivacyManagerEditorUtility.InitializeCatalog(catalog);
            string assetPath = AssetDatabase.GenerateUniqueAssetPath(
                "Assets/PrivacyEditorCacheTest.asset");
            AssetDatabase.CreateAsset(catalog, assetPath);
            _createdAssetPaths.Add(assetPath);

            PrivacyManagerEditorUtility.InvalidateProjectStateCache();
            int before = PrivacyManagerEditorUtility
                .SceneReferenceScanCountForTests;

            PrivacyManagerEditorUtility.GetReferencingScenes(catalog);
            int afterFirst = PrivacyManagerEditorUtility
                .SceneReferenceScanCountForTests;
            PrivacyManagerEditorUtility.GetReferencingScenes(catalog);
            int afterSecond = PrivacyManagerEditorUtility
                .SceneReferenceScanCountForTests;

            Assert.That(afterFirst, Is.EqualTo(before + 1));
            Assert.That(afterSecond, Is.EqualTo(afterFirst));

            PrivacyManagerEditorUtility.InvalidateProjectStateCache();
            PrivacyManagerEditorUtility.GetReferencingScenes(catalog);

            Assert.That(
                PrivacyManagerEditorUtility
                    .SceneReferenceScanCountForTests,
                Is.EqualTo(afterSecond + 1));
        }

        private T Track<T>(T value)
            where T : UnityEngine.Object
        {
            _created.Add(value);
            return value;
        }
    }

    internal sealed class TestPrivacyManagerProvider :
        UnityPrivacyConsentProviderFactoryAsset
    {
        public string PurposeId { get; set; }

        public override IReadOnlyList<string> PurposeIds =>
            new[] { PurposeId };

        public override IPrivacyConsentProvider CreateProvider(
            IServiceProvider services,
            PrivacyConsentCatalog catalog)
        {
            throw new NotSupportedException();
        }

        public override void Validate(PrivacyConsentCatalog catalog)
        {
        }
    }
}
