using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Purchasing;
using UnityArchitect.Systems.IAP;
using DomainProductType = UnityArchitect.Systems.IAP.IAPProductType;
using StoreProductType = UnityEngine.Purchasing.ProductType;
using static UnityArchitect.Core.Async.SafeEventInvoker;

namespace UnityArchitect.Platforms.Unity.IAP
{
    internal sealed partial class UnityIAPStore
    {
        private void HandleStoreDisconnected(
            StoreConnectionFailureDescription failure)
        {
            lock (_sync)
            {
                _canPurchase = false;
            }

            string message = failure?.Message;
            MarkDegraded(
                string.IsNullOrWhiteSpace(message)
                    ? "Unity IAP store disconnected."
                    : message);
        }

        private void HandleProductsFetched(List<Product> fetched)
        {
            TaskCompletionSource<bool> completion;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                completion = _productFetch;
            }

            try
            {
                IReadOnlyList<IAPProductSnapshot> snapshots =
                    CreateProductSnapshots(fetched);

                lock (_sync)
                {
                    if (_disposed)
                    {
                        return;
                    }

                    _products = snapshots;
                    _canPurchase = HasAvailableProduct(snapshots);
                }

                InvokeSafely(ProductsChanged, snapshots);
                CompleteFetch(true, completion);
            }
            catch (Exception exception)
            {
                string message =
                    "Unity IAP returned invalid product metadata: " +
                    exception.Message;
                MarkDegraded(message);
                CompleteFetch(true, completion, new InvalidOperationException(message, exception));
            }
        }

        private void HandleProductsFetchFailed(ProductFetchFailed failure)
        {
            string message = string.IsNullOrWhiteSpace(
                failure?.FailureReason)
                    ? "Unity IAP failed to fetch products."
                    : failure.FailureReason;
            TaskCompletionSource<bool> completion;
            int failedCount = failure?.FailedFetchProducts?.Count ?? 0;
            int definitionCount;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _degraded = true;
                _lastError = message;
                _canPurchase = HasAvailableProduct(_products);
                completion = _productFetch;
                definitionCount = _definitionsById.Count;
            }

            if (failedCount >= definitionCount)
            {
                CompleteFetch(true, completion, new InvalidOperationException(message));
            }
            else
            {
                CompleteFetch(true, completion);
            }
        }

        private void SetDefinitions(
            IReadOnlyList<IAPProductDefinition> products)
        {
            lock (_sync)
            {
                ThrowIfDisposed();
                _definitionsById.Clear();
                IAPProductDefinition[] ordered =
                    new IAPProductDefinition[products.Count];

                for (int index = 0; index < products.Count; index++)
                {
                    ordered[index] = products[index];
                    _definitionsById.Add(
                        products[index].Id,
                        products[index]);
                }

                _definitionOrder = Array.AsReadOnly(ordered);
            }
        }

        private void SetFallbackProducts(
            IReadOnlyList<IAPProductDefinition> products)
        {
            IAPProductSnapshot[] snapshots =
                new IAPProductSnapshot[products.Count];

            for (int index = 0; index < products.Count; index++)
            {
                IAPProductDefinition definition = products[index];
                snapshots[index] = CreateFallbackSnapshot(definition);
            }

            IReadOnlyList<IAPProductSnapshot> readOnly =
                Array.AsReadOnly(snapshots);

            lock (_sync)
            {
                ThrowIfDisposed();
                _products = readOnly;
                _canPurchase = false;
            }

            InvokeSafely(ProductsChanged, readOnly);
        }

        private IReadOnlyList<IAPProductSnapshot> CreateProductSnapshots(
            IReadOnlyList<Product> fetched)
        {
            Dictionary<string, Product> byId =
                new Dictionary<string, Product>(StringComparer.Ordinal);

            if (fetched != null)
            {
                for (int index = 0; index < fetched.Count; index++)
                {
                    Product product = fetched[index];

                    if (product != null &&
                        !string.IsNullOrWhiteSpace(product.uSku))
                    {
                        byId[product.uSku] = product;
                    }
                }
            }

            IReadOnlyList<IAPProductDefinition> definitions;

            lock (_sync)
            {
                definitions = _definitionOrder;
            }

            List<IAPProductSnapshot> snapshots =
                new List<IAPProductSnapshot>(definitions.Count);

            for (int index = 0; index < definitions.Count; index++)
            {
                IAPProductDefinition definition = definitions[index];

                if (!byId.TryGetValue(
                        definition.Id,
                        out Product product) ||
                    product.metadata == null)
                {
                    snapshots.Add(CreateFallbackSnapshot(definition));
                    continue;
                }

                IAPProductAvailability availability = product.availableToPurchase
                    ? IAPProductAvailability.Available
                    : IAPProductAvailability.Unavailable;
                if (Application.isEditor)
                {
                    // The editor's fake store prices every product at 0.01; the catalog's fallback shows the real one.
                    snapshots.Add(CreateFallbackSnapshot(definition, availability));
                    continue;
                }

                ProductMetadata metadata = product.metadata;
                snapshots.Add(
                    new IAPProductSnapshot(
                        definition.Id,
                        definition.Type,
                        availability,
                        metadata.localizedTitle,
                        metadata.localizedDescription,
                        metadata.localizedPriceString,
                        metadata.localizedPrice,
                        metadata.isoCurrencyCode));
            }

            return snapshots.AsReadOnly();
        }

        private static IAPProductSnapshot CreateFallbackSnapshot(
            IAPProductDefinition definition,
            IAPProductAvailability availability = IAPProductAvailability.Unknown)
        {
            string price = definition.FallbackPrice.ToString(
                "0.##",
                CultureInfo.InvariantCulture);

            if (!string.IsNullOrWhiteSpace(
                    definition.FallbackCurrencyCode))
            {
                price = definition.FallbackCurrencyCode + " " + price;
            }

            return new IAPProductSnapshot(
                definition.Id,
                definition.Type,
                availability,
                definition.FallbackTitle,
                definition.FallbackDescription,
                price,
                definition.FallbackPrice,
                definition.FallbackCurrencyCode);
        }

        private static List<ProductDefinition> CreateStoreDefinitions(
            IReadOnlyList<IAPProductDefinition> products)
        {
            List<ProductDefinition> result =
                new List<ProductDefinition>(products.Count);

            for (int index = 0; index < products.Count; index++)
            {
                IAPProductDefinition product = products[index];
                result.Add(
                    new ProductDefinition(
                        product.Id,
                        ResolveStoreSpecificId(product),
                        MapProductType(product.Type)));
            }

            return result;
        }

        private static string ResolveStoreSpecificId(
            IAPProductDefinition product)
        {
            string value;

            switch (Application.platform)
            {
                case RuntimePlatform.IPhonePlayer:
                case RuntimePlatform.tvOS:
                case RuntimePlatform.OSXPlayer:
                    value = product.AppleAppStoreId;
                    break;

                case RuntimePlatform.Android:
                    value = product.GooglePlayId;
                    break;

                default:
                    value = product.Id;
                    break;
            }

            return string.IsNullOrWhiteSpace(value)
                ? product.Id
                : value;
        }

        private static StoreProductType MapProductType(
            DomainProductType type)
        {
            switch (type)
            {
                case DomainProductType.NonConsumable:
                    return StoreProductType.NonConsumable;
                case DomainProductType.Subscription:
                    return StoreProductType.Subscription;
                default:
                    return StoreProductType.Consumable;
            }
        }

        private static bool HasAvailableProduct(
            IReadOnlyList<IAPProductSnapshot> products)
        {
            for (int index = 0; index < products.Count; index++)
            {
                if (products[index].Availability ==
                    IAPProductAvailability.Available)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
