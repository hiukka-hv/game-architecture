using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game.Splash
{
    /// <summary>Owns splash presentation timing and animations until settlement.</summary>
    /// <remarks>Exit waits only for the remaining minimum display duration of a committed enter.</remarks>
    public interface ISplashPresentation
    {
        UniTask PlayEnterAsync(CancellationToken cancellationToken = default);
        UniTask PlayExitAsync(CancellationToken cancellationToken = default);
    }
}