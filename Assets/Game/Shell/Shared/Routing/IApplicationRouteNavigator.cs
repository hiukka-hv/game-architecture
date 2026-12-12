using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game.ApplicationRouting
{
    /// <summary>Serializes navigation after the initial route handoff has completed.</summary>
    /// <remarks>Shutdown closes admission and awaits admitted operations, including queued operations,
    /// before releasing route ownership. Committed cleanup cannot be detached by caller cancellation.</remarks>
    public interface IApplicationRouteNavigator
    {
        ApplicationRoute CurrentRoute { get; }
        bool IsNavigating { get; }

        UniTask NavigateAsync(ApplicationRoute targetRoute, CancellationToken cancellationToken = default);
    }
}
