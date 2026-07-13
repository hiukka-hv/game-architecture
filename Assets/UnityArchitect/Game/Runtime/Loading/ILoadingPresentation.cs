using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game.Loading
{
    public interface ILoadingPresentation
    {
        UniTask ShowAsync(
            CancellationToken cancellationToken = default);
    }
}