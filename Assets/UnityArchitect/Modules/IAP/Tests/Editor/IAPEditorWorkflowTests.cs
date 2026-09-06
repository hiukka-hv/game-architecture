using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.IAP;
using UnityArchitect.Platforms.Unity.IAP.Editor;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.IAP.Tests
{
    public sealed class IAPEditorWorkflowTests
    {
        private const string SimulationAssetFolder =
            "Assets/UnityArchitect/Modules/IAP/Editor/Simulation/";

        [Test]
        public void ProcessorTemplate_IsEditableAndFailClosed()
        {
            string source = IAPImplementationAssetCreator
                .CreateProcessorTemplate("GamePurchaseProcessor");

            StringAssert.Contains(
                "class GamePurchaseProcessor : " +
                "UnityIAPPurchaseProcessorFactoryAsset",
                source);
            StringAssert.Contains("CreateProcessor(", source);
            StringAssert.Contains("IServiceProvider services", source);
            StringAssert.Contains(
                "IAPPurchaseProcessingResult.Deferred(",
                source);
            StringAssert.DoesNotContain(
                "IAPPurchaseProcessingResult.Fulfilled(",
                source);
        }

        [Test]
        public void VerificationTemplate_IsEditableAndFailClosed()
        {
            string source = IAPImplementationAssetCreator
                .CreateVerificationTemplate("GameReceiptVerifier");

            StringAssert.Contains(
                "class GameReceiptVerifier : " +
                "UnityIAPServerVerificationFactoryAsset",
                source);
            StringAssert.Contains("CreateVerifier(", source);
            StringAssert.Contains("IServiceProvider services", source);
            StringAssert.Contains(
                "IAPPurchaseVerificationResult.Deferred(",
                source);
            StringAssert.DoesNotContain(
                "IAPPurchaseVerificationResult.Verified(",
                source);
        }

        [TestCase("Player Purchase Processor", "PlayerPurchaseProcessor")]
        [TestCase("123 Processor", "_123Processor")]
        [TestCase("", "IAPImplementation")]
        public void GeneratedClassName_IsValidIdentifier(
            string input,
            string expected)
        {
            Assert.That(
                IAPImplementationAssetCreator.MakeValidClassName(input),
                Is.EqualTo(expected));
        }

        [TestCase("Assets/Game/Runtime/IAP/GameVerifier.cs", true)]
        [TestCase("Assets/Game/IAP/GameVerifier.cs", false)]
        [TestCase("Assets/Game/Editor/GameVerifier.cs", false)]
        [TestCase("Assets/Game/Tests/GameVerifier.cs", false)]
        [TestCase("Packages/com.game/GameVerifier.cs", false)]
        public void GeneratedImplementationPath_RequiresRuntimeAssetsFolder(
            string path,
            bool expected)
        {
            Assert.That(
                IAPImplementationAssetCreator.IsRuntimeImplementationPath(
                    path),
                Is.EqualTo(expected));
        }

        [Test]
        public void CreatableTypes_RejectNestedTestImplementations()
        {
            Assert.That(
                IAPImplementationAssetCreator.IsCreatableImplementationType(
                    typeof(NestedVerificationFactory),
                    typeof(UnityIAPServerVerificationFactoryAsset)),
                Is.False);
        }

        [Test]
        public void PurchaseSimulation_WithoutHandler_FailsClosed()
        {
            Func<
                IAPProductSnapshot,
                CancellationToken,
                Task<IAPEditorPurchaseSimulation.Decision>> previous =
                    IAPEditorPurchaseSimulation.SetHandler(null);

            try
            {
                InvalidOperationException exception =
                    Assert.ThrowsAsync<InvalidOperationException>(
                        async () => await IAPEditorPurchaseSimulation
                            .RequestAsync(
                                CreateProduct(),
                                CancellationToken.None));
                StringAssert.Contains(
                    "simulator is not available",
                    exception.Message);
            }
            finally
            {
                IAPEditorPurchaseSimulation.SetHandler(previous);
            }
        }

        [Test]
        public async Task PurchaseSimulation_ForwardsProductAndDecision()
        {
            IAPProductSnapshot received = null;
            Func<
                IAPProductSnapshot,
                CancellationToken,
                Task<IAPEditorPurchaseSimulation.Decision>> previous =
                    IAPEditorPurchaseSimulation.SetHandler(
                        (product, _) =>
                        {
                            received = product;
                            return Task.FromResult(
                                IAPEditorPurchaseSimulation.Decision
                                    .Confirmed);
                        });

            try
            {
                IAPProductSnapshot expected = CreateProduct();
                IAPEditorPurchaseSimulation.Decision decision =
                    await IAPEditorPurchaseSimulation.RequestAsync(
                        expected,
                        CancellationToken.None);

                Assert.That(received, Is.SameAs(expected));
                Assert.That(
                    decision,
                    Is.EqualTo(
                        IAPEditorPurchaseSimulation.Decision.Confirmed));
            }
            finally
            {
                IAPEditorPurchaseSimulation.SetHandler(previous);
            }
        }

        [Test]
        public void PurchaseSimulation_OrderHasNoRealStoreProof()
        {
            IAPStoreOrder order =
                IAPEditorPurchaseSimulation.CreateOrder("premium_access");

            Assert.That(order.Token, Is.Not.Empty);
            Assert.That(order.Order.ProductIds,
                Is.EqualTo(new[] { "premium_access" }));
            Assert.That(
                order.Order.Platform,
                Is.EqualTo(IAPEditorPurchaseSimulation.Platform));
            Assert.That(order.Order.Receipt, Is.Empty);
            Assert.That(order.Order.AppleJwsRepresentation, Is.Empty);
            Assert.That(order.Order.RequiresConfirmation, Is.True);
            Assert.That(order.Order.IsRestored, Is.False);
        }

        [Test]
        public void PurchaseSimulationAssets_WhenImported_FormGameViewOverlay()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                SimulationAssetFolder + "IAPPurchaseSimulation.prefab");
            VisualTreeAsset template =
                AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(
                    SimulationAssetFolder +
                    "IAPPurchaseSimulation.uxml");
            StyleSheet style = AssetDatabase.LoadAssetAtPath<StyleSheet>(
                SimulationAssetFolder + "IAPPurchaseSimulation.uss");

            Assert.That(prefab, Is.Not.Null);
            Assert.That(template, Is.Not.Null);
            Assert.That(style, Is.Not.Null);

            Assert.That(
                GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(
                    prefab),
                Is.Zero);

            TemplateContainer content = template.Instantiate();
            Assert.That(content.Q<VisualElement>("surface"), Is.Not.Null);
            Assert.That(content.Q<Label>("product-title"), Is.Not.Null);
            Assert.That(content.Q<Label>("product-price"), Is.Not.Null);
            Assert.That(
                content.Q<ScrollView>("purchase-scroll"),
                Is.Not.Null);
            Assert.That(content.Q<Button>("cancel-button"), Is.Not.Null);
            Assert.That(content.Q<Button>("buy-button"), Is.Not.Null);
            Assert.That(
                content.Q<Label>("cancel-button-label"),
                Is.Not.Null);
            Assert.That(
                content.Q<Label>("buy-button-label"),
                Is.Not.Null);
        }

        [Test]
        public void ProductOptions_WhenReadRepeatedly_ReuseCachedSnapshot()
        {
            IAPCatalogEditorUtility.Invalidate();
            int initialDiscoveryCount =
                IAPCatalogEditorUtility.ProductDiscoveryCount;
            Assert.That(
                IAPCatalogEditorUtility.TryGetCachedProductOptions(out _),
                Is.False);
            Assert.That(
                IAPCatalogEditorUtility.ProductDiscoveryCount,
                Is.EqualTo(initialDiscoveryCount));

            IAPCatalogEditorUtility.ProductOption[] first =
                IAPCatalogEditorUtility.GetProductOptions();
            Assert.That(
                IAPCatalogEditorUtility.ProductDiscoveryCount,
                Is.EqualTo(initialDiscoveryCount + 1));

            for (int index = 0; index < 20; index++)
            {
                Assert.That(
                    IAPCatalogEditorUtility.GetProductOptions(),
                    Is.SameAs(first));
            }

            Assert.That(
                IAPCatalogEditorUtility.ProductDiscoveryCount,
                Is.EqualTo(initialDiscoveryCount + 1));
            Assert.That(
                IAPCatalogEditorUtility.TryGetCachedProductOptions(
                    out IAPCatalogEditorUtility.ProductOption[] cached),
                Is.True);
            Assert.That(cached, Is.SameAs(first));
        }

        [Test]
        public void ProductIdState_WhenLoadingOrDuplicated_UsesDistinctState()
        {
            Assert.That(
                IAPProductIdPropertyDrawer.ResolveState(
                    false,
                    false,
                    "premium_access",
                    0),
                Is.EqualTo(EditorUiProperty.SelectorState.Loading));
            Assert.That(
                IAPProductIdPropertyDrawer.ResolveState(
                    false,
                    true,
                    "premium_access",
                    2),
                Is.EqualTo(EditorUiProperty.SelectorState.Ambiguous));
            Assert.That(
                IAPProductIdPropertyDrawer.IsOptionSelectable(1),
                Is.True);
            Assert.That(
                IAPProductIdPropertyDrawer.IsOptionSelectable(2),
                Is.False);
        }

        private static IAPProductSnapshot CreateProduct()
        {
            return new IAPProductSnapshot(
                "premium_access",
                IAPProductType.NonConsumable,
                IAPProductAvailability.Available,
                "Premium Access",
                "Unlock premium content.",
                "$4.99",
                4.99m,
                "USD");
        }

        private sealed class NestedVerificationFactory :
            UnityIAPServerVerificationFactoryAsset
        {
            public override UnityArchitect.Systems.IAP.IIAPPurchaseVerifier
                CreateVerifier(System.IServiceProvider services)
            {
                return null;
            }
        }
    }
}
