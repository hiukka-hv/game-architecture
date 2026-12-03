using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Resource
{
    /// <summary>
    /// Loads assets by key. Implementations hand ownership of each loaded asset to the returned handle.
    /// </summary>
    public interface IResourceLoader
    {
        Task<IResourceHandle<TResource>> LoadAsync<TResource>(
            string key,
            CancellationToken cancellationToken = default);

        Task<bool> ExistsAsync<TResource>(
            string key,
            CancellationToken cancellationToken = default);
    }
}