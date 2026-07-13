using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game.Flow
{
    public interface IGameFlow
    {
        UniTask RunAsync(
            CancellationToken cancellationToken = default);
    }
}