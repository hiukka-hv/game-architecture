using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Resource
{
    internal sealed class ResourceService : IResourceService
    {
        private readonly IResourceLoader _loader;

        public ResourceService(IResourceLoader loader)
        {
            _loader = loader
                ?? throw new ArgumentNullException(nameof(loader));
        }

        public Task<bool> ExistsAsync<TResource>(
            string key,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("Resource key cannot be null or whitespace.", nameof(key));
            }

            return _loader.ExistsAsync<TResource>(key, cancellationToken);
        }

        public async Task<IResourceHandle<TResource>> LoadAsync<TResource>(
            string key,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("Resource key cannot be null or whitespace.", nameof(key));
            }

            IResourceHandle<TResource> handle =
                await _loader.LoadAsync<TResource>(key, cancellationToken);

            if (handle == null)
            {
                throw new InvalidOperationException(
                    $"Resource loader returned null for '{key}'.");
            }

            if (cancellationToken.IsCancellationRequested)
            {
                handle.Release();
                cancellationToken.ThrowIfCancellationRequested();
            }

            if (handle.IsReleased)
            {
                throw new InvalidOperationException(
                    $"Resource loader returned a released handle for '{key}'.");
            }

            return handle;
        }
    }
}
