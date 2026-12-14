using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using static UnityArchitect.Core.Async.TaskCancellation;
using UnityEngine.Purchasing;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.IAP
{
    internal sealed partial class UnityIAPStore : IIAPStore
    {
        private async Task DrainOutstandingFetchesAsync(CancellationToken cancellationToken)
        {
            Task productFetch;
            Task purchaseFetch;
            lock (_sync)
            {
                ThrowIfDisposed();
                productFetch = _productFetch?.Task ?? Task.CompletedTask;
                purchaseFetch = _purchaseFetch?.Task ?? Task.CompletedTask;
            }

            // SDK fetch callbacks have no request ID. Do not replace an unresolved owner.
            await WaitForCallerAsync(Task.WhenAll(productFetch, purchaseFetch), cancellationToken).ConfigureAwait(false);
        }

        private async Task FetchOwnedAsync(
            bool fetchProducts,
            IReadOnlyList<IAPProductDefinition> products,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_sync)
            {
                ThrowIfDisposed();
                if (fetchProducts)
                {
                    _productFetch = completion;
                }
                else
                {
                    _purchaseFetch = completion;
                }
            }

            _ = DispatchFetchAsync(fetchProducts, products, completion);
            await WaitForCallerAsync(completion.Task, cancellationToken).ConfigureAwait(false);
        }

        private async Task DispatchFetchAsync(
            bool fetchProducts,
            IReadOnlyList<IAPProductDefinition> products,
            TaskCompletionSource<bool> completion)
        {
            try
            {
                await _dispatcher.InvokeAsync(() =>
                {
                    ThrowIfDisposed();
                    if (fetchProducts)
                    {
                        _controller.FetchProductsWithNoRetries(CreateStoreDefinitions(products));
                    }
                    else
                    {
                        _controller.FetchPurchases();
                    }
                }, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                CompleteFetch(fetchProducts, completion, exception);
            }
        }

        private void CompleteFetch(bool fetchProducts, TaskCompletionSource<bool> completion, Exception failure = null)
        {
            if (completion == null)
            {
                return;
            }

            lock (_sync)
            {
                if (fetchProducts && ReferenceEquals(_productFetch, completion))
                {
                    _productFetch = null;
                }
                else if (!fetchProducts && ReferenceEquals(_purchaseFetch, completion))
                {
                    _purchaseFetch = null;
                }

                if (failure == null)
                {
                    completion.TrySetResult(true);
                }
                else
                {
                    completion.TrySetException(failure);
                    _ = completion.Task.Exception;
                }
            }
        }
    }
}
