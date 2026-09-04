using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.IAP;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.IAP.Tests
{
    [Timeout(5000)]
    public sealed class IAPValueContractTests
    {
        [Test]
        public void ProductDefinition_WhenCreated_NormalizesIdentifiers()
        {
            var product = new IAPProductDefinition(
                " coins_small ",
                IAPProductType.Consumable,
                " google.coins ",
                " apple.coins ",
                fallbackPrice: 0.99m,
                fallbackCurrencyCode: " usd ");

            Assert.That(product.Id, Is.EqualTo("coins_small"));
            Assert.That(product.GooglePlayId, Is.EqualTo("google.coins"));
            Assert.That(
                product.AppleAppStoreId,
                Is.EqualTo("apple.coins"));
            Assert.That(product.FallbackCurrencyCode, Is.EqualTo("USD"));
        }

        [TestCase(-1)]
        [TestCase(3)]
        public void ProductDefinition_WhenTypeInvalid_RejectsValue(int value)
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new IAPProductDefinition(
                    "coins_small",
                    (IAPProductType)value));
        }

        [Test]
        public void ProductDefinition_WhenPriceOrCurrencyInvalid_RejectsValue()
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new IAPProductDefinition(
                    "coins_small",
                    IAPProductType.Consumable,
                    fallbackPrice: -0.01m));
            Assert.Throws<ArgumentException>(
                () => new IAPProductDefinition(
                    "coins_small",
                    IAPProductType.Consumable,
                    fallbackCurrencyCode: "US1"));
        }

        [Test]
        public void PurchaseOrder_WhenSourceChanges_RetainsImmutableCopy()
        {
            var productIds = new List<string> { " coins_small " };
            var order = new IAPPurchaseOrder(
                " order-1 ",
                null,
                productIds,
                null,
                null,
                null,
                false,
                true);

            productIds[0] = "remove_ads";
            productIds.Add("subscription");

            Assert.That(order.OrderId, Is.EqualTo("order-1"));
            Assert.That(order.ProductIds, Is.EqualTo(new[] { "coins_small" }));
            Assert.That(order.TransactionId, Is.Empty);
            Assert.That(order.Receipt, Is.Empty);
        }

        [Test]
        public void PurchaseOrder_WhenProductsDuplicate_RejectsOrder()
        {
            Assert.Throws<ArgumentException>(
                () => new IAPPurchaseOrder(
                    "order-1",
                    "transaction-1",
                    new[] { "coins_small", "coins_small" },
                    "test",
                    string.Empty,
                    string.Empty,
                    false,
                    true));
        }

        [Test]
        public void ServiceSnapshot_WhenSourceChanges_RetainsImmutableCopy()
        {
            IAPProductSnapshot product = CreateProduct();
            var products = new List<IAPProductSnapshot> { product };
            var snapshot = new IAPServiceSnapshot(
                IAPServiceState.Ready,
                products,
                true,
                0,
                null);

            products.Clear();

            Assert.That(snapshot.Products, Has.Count.EqualTo(1));
            Assert.That(snapshot.CanPurchase, Is.True);
            Assert.That(
                snapshot.TryGetProduct("coins_small", out IAPProductSnapshot found),
                Is.True);
            Assert.That(found, Is.SameAs(product));
        }

        [Test]
        public void StoreFailure_WhenStatusSucceeded_RejectsFailure()
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new IAPStorePurchaseFailure(
                    "coins_small",
                    IAPPurchaseStatus.Succeeded));
        }

        [Test]
        public void Catalog_WhenStoreIdentifierRepeats_RejectsCatalog()
        {
            IAPCatalog catalog = ScriptableObject.CreateInstance<IAPCatalog>();

            try
            {
                SerializedObject serialized = new SerializedObject(catalog);
                SerializedProperty entries =
                    serialized.FindProperty("entries");
                entries.arraySize = 2;
                ConfigureEntry(entries.GetArrayElementAtIndex(0), "coins_small");
                ConfigureEntry(entries.GetArrayElementAtIndex(1), "coins_large");
                serialized.ApplyModifiedPropertiesWithoutUndo();

                InvalidOperationException exception = Assert.Throws<
                    InvalidOperationException>(catalog.Validate);

                Assert.That(exception.Message, Does.Contain("Google Play"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(catalog);
            }
        }

        private static void ConfigureEntry(
            SerializedProperty entry,
            string productId)
        {
            entry.FindPropertyRelative("id").stringValue = productId;
            entry.FindPropertyRelative("productType").enumValueIndex =
                (int)IAPProductType.Consumable;
            entry.FindPropertyRelative("googlePlayId").stringValue =
                "shared.store.id";
            entry.FindPropertyRelative("fallbackCurrencyCode").stringValue =
                "USD";
        }

        private static IAPProductSnapshot CreateProduct()
        {
            return new IAPProductSnapshot(
                "coins_small",
                IAPProductType.Consumable,
                IAPProductAvailability.Available,
                "Coins",
                string.Empty,
                "$0.99",
                0.99m,
                "USD");
        }
    }
}
