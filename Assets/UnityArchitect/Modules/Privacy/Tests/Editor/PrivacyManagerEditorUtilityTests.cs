using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Privacy;
using UnityArchitect.Platforms.Unity.Privacy.AppOwned;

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
        public void ProviderChoice_RevalidatesOwnerAndSupportsUndo()
        {
            PrivacyConfiguration owner = Track(ScriptableObject.CreateInstance<PrivacyConfiguration>());
            AppOwnedPrivacyConsentProviderFactoryAsset first = Track(ScriptableObject.CreateInstance<AppOwnedPrivacyConsentProviderFactoryAsset>());
            AppOwnedPrivacyConsentProviderFactoryAsset second = Track(ScriptableObject.CreateInstance<AppOwnedPrivacyConsentProviderFactoryAsset>());
            string firstPath = AssetDatabase.GenerateUniqueAssetPath("Assets/PrivacyProviderFirst.asset");
            string secondPath = AssetDatabase.GenerateUniqueAssetPath("Assets/PrivacyProviderSecond.asset");
            _createdAssetPaths.Add(firstPath);
            _createdAssetPaths.Add(secondPath);
            AssetDatabase.CreateAsset(first, firstPath);
            AssetDatabase.CreateAsset(second, secondPath);
            Assert.That(PrivacyManagerEditorUtility.FindFirstProviderAsset(typeof(AppOwnedPrivacyConsentProviderFactoryAsset)), Is.Null);
            PrivacyManagerWindow window = ScriptableObject.CreateInstance<PrivacyManagerWindow>();
            try
            {
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                typeof(PrivacyManagerWindow).GetField("_configuration", flags).SetValue(window, owner);
                typeof(PrivacyManagerWindow).GetField("_providerOptions", flags).SetValue(window,
                    new[] { new PrivacyManagerEditorUtility.ProviderOption(typeof(AppOwnedPrivacyConsentProviderFactoryAsset), "Test") });
                typeof(PrivacyManagerWindow).GetField("_providerTypeIndex", flags).SetValue(window, 0);
                var apply = typeof(PrivacyManagerWindow).GetMethod("TryAssignProvider", flags);
                var snapshot = new UnityArchitect.Platforms.Unity.EditorUi.EditorUiSelectionSnapshot(owner);
                Assert.That(apply.Invoke(window, new object[] { owner, typeof(AppOwnedPrivacyConsentProviderFactoryAsset), second, snapshot }), Is.True);
                Assert.That(owner.ProviderFactory, Is.SameAs(second));
                Assert.That(apply.Invoke(window, new object[] { owner, typeof(AppOwnedPrivacyConsentProviderFactoryAsset), first, snapshot }), Is.False);
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                Assert.That(owner.ProviderFactory, Is.Null);
                snapshot = new UnityArchitect.Platforms.Unity.EditorUi.EditorUiSelectionSnapshot(owner);
                AssetDatabase.DeleteAsset(secondPath);
                Assert.That(apply.Invoke(window, new object[] { owner, typeof(AppOwnedPrivacyConsentProviderFactoryAsset), second, snapshot }), Is.False);
            }
            finally
            {
                Undo.ClearUndo(owner);
                UnityEngine.Object.DestroyImmediate(window);
            }
        }

        [Test]
        public void ManagerSelection_DoesNotChooseAmongMultipleOwnersOrRecoverAfterClear()
        {
            string firstPath = AssetDatabase.GenerateUniqueAssetPath("Assets/OwnerSelectionFirst.asset");
            string secondPath = AssetDatabase.GenerateUniqueAssetPath("Assets/OwnerSelectionSecond.asset");
            PrivacyConfiguration first = ScriptableObject.CreateInstance<PrivacyConfiguration>();
            PrivacyConfiguration second = ScriptableObject.CreateInstance<PrivacyConfiguration>();
            PrivacyManagerWindow window = null;
            try
            {
                AssetDatabase.CreateAsset(first, firstPath);
                AssetDatabase.CreateAsset(second, secondPath);
                window = ScriptableObject.CreateInstance<PrivacyManagerWindow>();
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var selection = typeof(PrivacyManagerWindow).GetField("_configuration", flags);
                Assert.That(selection.GetValue(window), Is.Null);
                selection.SetValue(window, first);
                AssetDatabase.DeleteAsset(firstPath);
                typeof(PrivacyManagerWindow).GetMethod("OnDisable", flags).Invoke(window, null);
                typeof(PrivacyManagerWindow).GetMethod("OnEnable", flags).Invoke(window, null);
                Assert.That((UnityEngine.Object)selection.GetValue(window) == null, Is.True);
                selection.SetValue(window, null);
                typeof(PrivacyManagerWindow).GetMethod("OnDisable", flags).Invoke(window, null);
                typeof(PrivacyManagerWindow).GetMethod("OnEnable", flags).Invoke(window, null);
                Assert.That(selection.GetValue(window), Is.Null);
            }
            finally
            {
                if (window != null) UnityEngine.Object.DestroyImmediate(window);
                AssetDatabase.DeleteAsset(firstPath);
                AssetDatabase.DeleteAsset(secondPath);
            }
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
