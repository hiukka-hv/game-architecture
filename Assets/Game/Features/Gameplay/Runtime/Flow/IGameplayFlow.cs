using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game.Gameplay
{
    public interface IGameplayFlow
    {
        bool IsGameplayActive { get; }

        UniTask StartGameplayAsync(
            CancellationToken cancellationToken = default);

        UniTask ReturnToMenuAsync(
            CancellationToken cancellationToken = default);
    }
}
