using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace UnityArchitect.Platforms.Unity.Resource
{
    /// <summary>
    /// Argument validation and Addressables operation handling shared by the resource adapters.
    /// </summary>
    internal static class UnityResourceOperations
    {
        public static string RequireKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("Resource key cannot be null or whitespace.", nameof(key));
            }

            return key;
        }

        /// <summary>
        /// Awaits an Addressables operation and throws <see cref="InvalidOperationException"/> unless it
        /// succeeded. Cancellation is rethrown unchanged. The caller still owns the handle on failure.
        /// </summary>
        /// <param name="loadedType">The requested asset type for loads; null for instantiation.</param>
        public static async UniTask AwaitSucceededAsync(
            AsyncOperationHandle handle,
            string key,
            Type loadedType,
            CancellationToken cancellationToken)
        {
            try
            {
                await handle.ToUniTask(cancellationToken: cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                throw new InvalidOperationException(
                    CreateFailureMessage(key, loadedType),
                    handle.OperationException ?? exception);
            }

            if (handle.Status != AsyncOperationStatus.Succeeded)
            {
                throw new InvalidOperationException(CreateFailureMessage(key, loadedType), handle.OperationException);
            }
        }

        private static string CreateFailureMessage(string key, Type loadedType)
        {
            return loadedType == null
                ? $"Failed to instantiate resource '{key}'."
                : $"Failed to load resource '{key}' as '{loadedType.FullName}'.";
        }
    }
}
