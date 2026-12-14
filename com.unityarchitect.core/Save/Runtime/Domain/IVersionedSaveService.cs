using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Save
{
    /// <summary>
    /// Saves values inside a checksummed envelope that records a schema version, and migrates older
    /// schemas forward on load.
    /// </summary>
    public interface IVersionedSaveService
    {
        Task SaveAsync<TValue>(
            string key,
            TValue value,
            int schemaVersion,
            CancellationToken cancellationToken = default);

        Task<VersionedSaveLoadResult<TValue>> TryLoadAsync<TValue>(
            string key,
            int targetSchemaVersion,
            CancellationToken cancellationToken = default);
    }
}
