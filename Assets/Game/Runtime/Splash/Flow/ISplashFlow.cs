using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game.Splash
{
    /// <summary>Serializes splash animations against the current scene-owned attachment.</summary>
    /// <remarks>
    /// An admitted animation is awaited to settlement, including after cancellation. Success requires
    /// its original attachment to remain current. The application owner must await settlement before
    /// releasing dependent services. Disposal rejects new work and defers internal resource release.
    /// </remarks>
    public interface ISplashFlow
    {
        UniTask PlayEnterAsync(CancellationToken cancellationToken = default);
        UniTask PlayExitAsync(CancellationToken cancellationToken = default);
    }
}