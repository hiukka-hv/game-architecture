using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Resource
{
    public interface IResourceLoader
    {
        Task<IResourceHandle<TResource>> LoadAsync<TResource>(
            string key,
            CancellationToken cancellationToken = default);
    }
}