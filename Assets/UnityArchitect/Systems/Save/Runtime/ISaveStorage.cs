using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Save
{
    public interface ISaveStorage
    {
        Task WriteAsync(
            string key,
            byte[] data,
            CancellationToken cancellationToken = default);

        Task<byte[]> ReadAsync(
            string key,
            CancellationToken cancellationToken = default);

        Task<byte[]> TryReadAsync(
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