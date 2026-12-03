using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Resource
{
    /// <summary>
    /// Loads assets by key and returns a handle the caller must release.
    /// </summary>
    public interface IResourceService
    {
        Task<IResourceHandle<TResource>> LoadAsync<TResource>(
            string key,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Returns whether the key resolves to at least one asset of the requested type, without loading it. Use it
        /// to validate addresses early and report a missing address clearly.
        /// </summary>
        Task<bool> ExistsAsync<TResource>(
            string key,
            CancellationToken cancellationToken = default);
    }
}