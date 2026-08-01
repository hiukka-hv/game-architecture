using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Save
{
    public interface ISaveService
    {
        Task SaveAsync<TValue>(
            string key,
            TValue value,
            CancellationToken cancellationToken = default);

        Task<TValue> LoadAsync<TValue>(
            string key,
            CancellationToken cancellationToken = default);

        Task<SaveLoadResult<TValue>> TryLoadAsync<TValue>(
            string key,
            CancellationToken cancellationToken = default);

        Task<bool> ExistsAsync(
            string key,
            CancellationToken cancellationToken = default);

        Task DeleteAsync(
            string key,
            CancellationToken cancellationToken = default);

        Task DeleteAllAsync(
            CancellationToken cancellationToken = default);
    }
}