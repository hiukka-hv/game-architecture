using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.RemoteConfig
{
    /// <summary>Session-only overrides applied through the normal snapshot output pipeline.</summary>
    public interface IRemoteConfigOverrides
    {
        RemoteConfigSnapshot BaseSnapshot { get; }
        bool IsOverridden(string key);
        Task SetOverrideAsync(string key, RemoteConfigValue value, CancellationToken cancellationToken = default);
        Task ClearOverrideAsync(string key, CancellationToken cancellationToken = default);
    }
}
