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
    }
}