using System.Threading;
using Cysharp.Threading.Tasks;

namespace UnityArchitect.GameFlow
{
    public interface IGameFlow
    {
        bool IsCompleted { get; }

        UniTask RunAsync(CancellationToken cancellationToken = default);
    }
}
