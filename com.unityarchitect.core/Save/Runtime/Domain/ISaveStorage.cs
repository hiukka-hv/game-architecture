using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Save
{
    /// <summary>
    /// Raw byte storage behind <see cref="ISaveService"/>. Writes must be atomic: a failed write leaves
    /// the previous content readable.
    /// </summary>
    public interface ISaveStorage
    {
        /// <summary>Atomically replaces the bytes stored under the key.</summary>
        Task WriteAsync(string key, byte[] data, CancellationToken cancellationToken = default);

        /// <summary>Reads the bytes; throws when nothing is stored under the key.</summary>
        Task<byte[]> ReadAsync(string key, CancellationToken cancellationToken = default);

        /// <summary>Reads the bytes, or returns null when nothing is stored under the key.</summary>
        Task<byte[]> TryReadAsync(string key, CancellationToken cancellationToken = default);

        /// <summary>Returns whether bytes are stored under the key.</summary>
        Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default);

        /// <summary>Removes the key and its backup remnants.</summary>
        Task DeleteAsync(string key, CancellationToken cancellationToken = default);

        /// <summary>Removes every key.</summary>
        Task DeleteAllAsync(CancellationToken cancellationToken = default);
    }
}