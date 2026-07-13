using System.Threading;
using Cysharp.Threading.Tasks;

namespace UnityArchitect.GameFlow
{
    public interface IGameFlow
    {
        UniTask RunAsync(
            CancellationToken cancellationToken = default);
    }
}
