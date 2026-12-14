using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Save
{
    /// <summary>
    /// Stores and loads values by key. Keys may contain only letters, digits, hyphens and underscores
    /// (see <see cref="SaveKeyValidator"/>). Stored values are never null.
    /// </summary>
    public interface ISaveService
    {
        /// <summary>Serializes the value and writes it durably under the key, replacing any previous value.</summary>
        Task SaveAsync<TValue>(string key, TValue value, CancellationToken cancellationToken = default);

        /// <summary>Loads the value; throws when the save is missing or cannot be read.</summary>
        Task<TValue> LoadAsync<TValue>(string key, CancellationToken cancellationToken = default);

        /// <summary>Loads the value and reports a missing or corrupted save as a status instead of throwing.</summary>
        Task<SaveLoadResult<TValue>> TryLoadAsync<TValue>(string key, CancellationToken cancellationToken = default);

        /// <summary>Returns whether a save exists for the key.</summary>
        Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default);

        /// <summary>Deletes the save and its backup remnants; succeeds when nothing exists.</summary>
        Task DeleteAsync(string key, CancellationToken cancellationToken = default);

        /// <summary>Deletes every save owned by this service.</summary>
        Task DeleteAllAsync(CancellationToken cancellationToken = default);
    }
}