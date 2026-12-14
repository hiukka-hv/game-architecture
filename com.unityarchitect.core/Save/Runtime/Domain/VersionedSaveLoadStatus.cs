
namespace UnityArchitect.Systems.Save
{
    /// <summary>
    /// Outcome of loading a versioned save.
    /// </summary>
    public enum VersionedSaveLoadStatus
    {
        Succeeded = 0,
        NotFound = 1,
        Corrupted = 2,
        NewerSchema = 3,
        MigrationMissing = 4,

        /// <summary>A registered migration threw or returned null; the stored data was read and is intact.</summary>
        MigrationFailed = 5
    }
}
