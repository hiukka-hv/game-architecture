using System.Threading;
using Cysharp.Threading.Tasks;

namespace UnityArchitect.GameFlow
{
    public interface IGameFlowFailureHandler
    {
        UniTask HandleAsync(GameFlowFailure failure, CancellationToken cancellationToken = default);
    }
}
