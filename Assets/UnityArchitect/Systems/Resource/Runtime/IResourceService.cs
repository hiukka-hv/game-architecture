using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Resource
{
    public interface IResourceService
    {
        Task<IResourceHandle<TResource>> LoadAsync<TResource>(
            string key,
            CancellationToken cancellationToken = default);
    }
}