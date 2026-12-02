using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.RemoteConfig
{
    /// <summary>
    /// Read access to the active Remote Config values. Reads are safe from any thread;
    /// <see cref="RefreshAsync"/> serializes with other refreshes and override changes.
    /// </summary>
    public interface IRemoteConfigService
    {
        /// <summary>Gets the active snapshot: defaults, cache or remote values with any overrides applied.</summary>
        RemoteConfigSnapshot Current { get; }

        /// <summary>Gets whether a provider is configured; without one, refreshing only reloads the cache.</summary>
        bool HasRemoteSource { get; }

        /// <summary>Gets the last non-fatal problem (cache, apply or fetch failure), or null when healthy.</summary>
        string LastError { get; }

        /// <summary>Raised after a snapshot with different values becomes current.</summary>
        event Action<RemoteConfigSnapshot> Changed;

        /// <summary>
        /// Fetches provider values, persists them to the cache and makes them current. A provider failure keeps the
        /// previous values and throws <see cref="InvalidOperationException"/>.
        /// </summary>
        Task<RemoteConfigSnapshot> RefreshAsync(CancellationToken cancellationToken = default);
    }
}
