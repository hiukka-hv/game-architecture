using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Resource
{
    internal sealed class ResourceService : IResourceService
    {
        private readonly IResourceLoader _loader;

        public ResourceService(
            IResourceLoader loader)
        {
            _loader = loader
                ?? throw new ArgumentNullException(nameof(loader));
        }

        public Task<IResourceHandle<TResource>> LoadAsync<TResource>(
            string key,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException(
                    "Resource key cannot be null or whitespace.",
                    nameof(key));
            }

            return _loader.LoadAsync<TResource>(
                key,
                cancellationToken);
        }
    }
}