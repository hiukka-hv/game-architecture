using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game.Splash
{
    public interface ISplashFlow
    {
        UniTask PlayEnterAsync(
            CancellationToken cancellationToken = default);

        UniTask PlayExitAsync(
            CancellationToken cancellationToken = default);
    }
}